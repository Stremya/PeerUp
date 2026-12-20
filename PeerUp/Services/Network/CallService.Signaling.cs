using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PeerUp.Services.Network //TCP-логика
{
    public partial class CallService
    {
        private static void ConfigureKeepAlive(Socket socket)
        {
            try
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 10);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 3);
            }
            catch
            {
               // базовый KeepAlive уже достаточен
            }
        }

        private void StartListeningForIncomingCalls(int port)
        {
            try
            {
                _tcpListener = new TcpListener(IPAddress.Any, port);
                _tcpListener.Start();

                _ = Task.Run(async () =>
                {
                    while (Volatile.Read(ref _disposed) == 0 && _tcpListener != null)
                    {
                        try
                        {
                            TcpClient incomingClient = await _tcpListener.AcceptTcpClientAsync();
                            ConfigureKeepAlive(incomingClient.Client);

                            NetworkStream stream = incomingClient.GetStream();
                            StreamReader reader = new StreamReader(stream, Encoding.UTF8, false, 512, leaveOpen: true);

                            bool isBusy;
                            lock (_connectionLock)
                            {
                                isBusy = Volatile.Read(ref _disposed) != 0 || _isInCall || _activeTcpClient != null || _hasActiveSession;
                                if (!isBusy)
                                {
                                    _activeTcpClient = incomingClient;
                                    _activeStream = stream;
                                    _streamReader = reader;
                                    _hasActiveSession = true;
                                }
                            }

                            if (isBusy)
                            {
                                _ = Task.Run(async () =>
                                {
                                    try
                                    {
                                        await SendControlCommand(stream, "BUSY");
                                    }
                                    catch { }
                                    finally
                                    {
                                        reader.Dispose();
                                        stream.Dispose();
                                        incomingClient.Close();
                                    }
                                });
                                continue;
                            }

                            string? firstLine;
                            try
                            {
                                using var handshakeCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                                firstLine = await reader.ReadLineAsync(handshakeCts.Token);
                            }
                            catch (OperationCanceledException)
                            {
                                firstLine = null;
                            }
                            catch (Exception ex)
                            {
                                _logger.Log($"[CallService] Ошибка чтения рукопожатия CALL: {ex.Message}");
                                firstLine = null;
                            }

                            if (string.IsNullOrEmpty(firstLine) || !firstLine.StartsWith("CALL:") ||
                                !int.TryParse(firstLine.AsSpan(5), out int callerMediaPort) ||
                                callerMediaPort is < 1 or > 65535)
                            {
                                _logger.Log($"[CallService] Некорректный входящий запрос: {firstLine ?? "null"}");
                                CleanupCallResources(notifyCallEnded: false);
                                continue;
                            }

                            bool sessionStillValid;
                            lock (_connectionLock)
                            {
                                sessionStillValid = Volatile.Read(ref _disposed) == 0 && _hasActiveSession && _activeTcpClient == incomingClient;
                                if (sessionStillValid)
                                {
                                    _pendingRemoteMediaPort = callerMediaPort;
                                }
                            }

                            if (!sessionStillValid)
                            {
                                CleanupCallResources(notifyCallEnded: false);
                                continue;
                            }

                            string remoteIp = (incomingClient.Client.RemoteEndPoint as IPEndPoint)?.Address?.ToString() ?? "Unknown";
                            IncomingCallReceived?.Invoke(remoteIp);

                            _ = Task.Run(async () => await ListenControlCommandsAsync());
                        }
                        catch (ObjectDisposedException)
                        {
                            break;
                        }
                        catch (SocketException) when (Volatile.Read(ref _disposed) != 0)
                        {
                            break;
                        }
                        catch (Exception ex)
                        {
                            _logger.Log($"[CallService] Ошибка при ожидании входящего звонка: {ex.Message}");
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.Log($"[CallService] Не удалось запустить прослушивание порта {port}: {ex.Message}");
            }
        }

        public async Task StartOutgoingCallAsync(string targetIp, int port)
        {
            lock (_connectionLock)
            {
                if (_isInCall || _hasActiveSession || Volatile.Read(ref _disposed) != 0) return;
                _hasActiveSession = true;
            }

            TcpClient? client = null;
            NetworkStream? stream = null;
            StreamReader? reader = null;
            UdpClient? localUdp = null;
            CancellationTokenSource? localCts = null;

            try
            {
                client = new TcpClient();
                await client.ConnectAsync(targetIp, port);
                ConfigureKeepAlive(client.Client);

                stream = client.GetStream();
                reader = new StreamReader(stream, Encoding.UTF8, false, 512, leaveOpen: true);

                lock (_connectionLock)
                {
                    if (Volatile.Read(ref _disposed) != 0 || !_hasActiveSession)
                    {
                        reader.Dispose();
                        stream.Dispose();
                        client.Close();
                        _hasActiveSession = false;
                        return;
                    }
                    _activeTcpClient = client;
                    _activeStream = stream;
                    _streamReader = reader;
                }

                localUdp = new UdpClient(_localMediaPort);
                if (localUdp.Client.LocalEndPoint is not IPEndPoint localEndPoint)
                {
                    throw new InvalidOperationException("Не удалось определить локальный UDP-порт.");
                }
                int actualLocalMediaPort = localEndPoint.Port;

                await SendControlCommand(stream, $"CALL:{actualLocalMediaPort}");

                string? response;
                try
                {
                    using var handshakeCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    response = await reader.ReadLineAsync(handshakeCts.Token);
                }
                catch (OperationCanceledException)
                {
                    response = null;
                }

                if (string.IsNullOrEmpty(response) || !response.StartsWith("ACCEPT:"))
                {
                    _logger.Log($"[CallService] Звонок отклонен: {response ?? "нет ответа"}");
                    CloseAndDisposeUdp(localUdp);
                    await HangUpAsync();
                    return;
                }

                if (!int.TryParse(response.AsSpan(7), out int remoteMediaPort) ||
                    remoteMediaPort is < 1 or > 65535)
                {
                    _logger.Log("[CallService] Ошибка парсинга порта из ответа ACCEPT.");
                    CloseAndDisposeUdp(localUdp);
                    await HangUpAsync();
                    return;
                }

                IPEndPoint remoteEndPoint = await ResolveRemoteEndPointAsync(targetIp, remoteMediaPort);
                localCts = new CancellationTokenSource();

                bool activated;
                lock (_connectionLock)
                {
                    activated = Volatile.Read(ref _disposed) == 0 && _hasActiveSession && _activeTcpClient == client;
                    if (activated)
                    {
                        var oldCts = Interlocked.Exchange(ref _callCts, localCts);
                        CancelAndDisposeCts(oldCts);

                        var oldUdp = Interlocked.Exchange(ref _mediaUdpClient, localUdp);
                        CloseAndDisposeUdp(oldUdp);

                        _remoteMediaEndPoint = remoteEndPoint;
                        _isInCall = true;
                    }
                }

                if (!activated)
                {
                    CloseAndDisposeUdp(localUdp);
                    CancelAndDisposeCts(localCts);
                    return;
                }

                localUdp = null;
                localCts = null;

                StartAudioLoop();
                StartVideoLoop();
                _ = Task.Run(async () => await ListenControlCommandsAsync());
            }
            catch (Exception ex)
            {
                CloseAndDisposeUdp(localUdp);
                CancelAndDisposeCts(localCts);
                _logger.Log($"[CallService] Ошибка при исходящем звонке: {ex.Message}");
                await HangUpAsync();
                throw;
            }
        }

        public async Task AcceptIncomingCallAsync()
        {
            if (Volatile.Read(ref _disposed) != 0) return;

            TcpClient? client;
            NetworkStream? stream;
            int? remotePort;

            lock (_connectionLock)
            {
                if (_activeTcpClient == null || _activeStream == null || _isInCall || !_hasActiveSession) return;
                client = _activeTcpClient;
                stream = _activeStream;
                remotePort = _pendingRemoteMediaPort;
            }

            if (remotePort == null || remotePort.Value is < 1 or > 65535)
            {
                _logger.Log("[CallService] Невозможно принять звонок: порт собеседника неизвестен или некорректен.");
                await HangUpAsync();
                return;
            }

            UdpClient? localUdp = null;
            CancellationTokenSource? localCts = null;

            try
            {
                ConfigureKeepAlive(client.Client);

                localUdp = new UdpClient(_localMediaPort);
                if (localUdp.Client.LocalEndPoint is not IPEndPoint localEndPoint)
                {
                    throw new InvalidOperationException("Не удалось определить локальный UDP-порт.");
                }
                int actualLocalMediaPort = localEndPoint.Port;

                await SendControlCommand(stream, $"ACCEPT:{actualLocalMediaPort}");

                var remoteEndPoint = client.Client.RemoteEndPoint as IPEndPoint;
                string remoteIp = remoteEndPoint?.Address?.ToString() ?? "127.0.0.1";
                IPEndPoint resolvedRemoteEndPoint = await ResolveRemoteEndPointAsync(remoteIp, remotePort.Value);
                localCts = new CancellationTokenSource();

                bool activated;
                lock (_connectionLock)
                {
                    activated = Volatile.Read(ref _disposed) == 0 && _hasActiveSession && _activeTcpClient == client;
                    if (activated)
                    {
                        var oldCts = Interlocked.Exchange(ref _callCts, localCts);
                        CancelAndDisposeCts(oldCts);

                        var oldUdp = Interlocked.Exchange(ref _mediaUdpClient, localUdp);
                        CloseAndDisposeUdp(oldUdp);

                        _remoteMediaEndPoint = resolvedRemoteEndPoint;
                        _isInCall = true;
                    }
                }

                if (!activated)
                {
                    CloseAndDisposeUdp(localUdp);
                    CancelAndDisposeCts(localCts);
                    return;
                }

                localUdp = null;
                localCts = null;

                StartAudioLoop();
                StartVideoLoop();
            }
            catch (Exception ex)
            {
                CloseAndDisposeUdp(localUdp);
                CancelAndDisposeCts(localCts);
                _logger.Log($"[CallService] Ошибка при принятии входящего звонка: {ex.Message}");
                await HangUpAsync();
            }
        }

        public async Task HangUpAsync()
        {
            if (Volatile.Read(ref _disposed) != 0) return;

            try
            {
                NetworkStream? stream;
                TcpClient? client;
                lock (_connectionLock)
                {
                    stream = _activeStream;
                    client = _activeTcpClient;
                }

                if (stream != null && client?.Connected == true)
                {
                    await SendControlCommand(stream, "HANGUP");
                }
            }
            catch (Exception ex)
            {
                _logger.Log($"[CallService] Ошибка при отправке HANGUP: {ex.Message}");
            }
            finally
            {
                CleanupCallResources(notifyCallEnded: true);
            }
        }

        private async Task ListenControlCommandsAsync()
        {
            StreamReader? reader;
            TcpClient? expectedClient;
            lock (_connectionLock)
            {
                reader = _streamReader;
                expectedClient = _activeTcpClient;
            }
            if (reader == null || expectedClient == null) return;

            try
            {
                while (Volatile.Read(ref _disposed) == 0)
                {
                    TcpClient? client;
                    bool hasSession;
                    lock (_connectionLock)
                    {
                        client = _activeTcpClient;
                        hasSession = _hasActiveSession;
                    }

                    if (client == null || client != expectedClient || !client.Connected)
                    {
                        if (hasSession)
                        {
                            CleanupCallResources(notifyCallEnded: true);
                        }
                        break;
                    }

                    string? command = await reader.ReadLineAsync();
                    if (string.IsNullOrEmpty(command))
                    {
                        CleanupCallResources(notifyCallEnded: true);
                        break;
                    }

                    if (command == "HANGUP" || command == "BUSY")
                    {
                        _logger.Log($"[CallService] Получена команда: {command}");
                        CleanupCallResources(notifyCallEnded: true);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                bool shouldCleanup;
                lock (_connectionLock)
                {
                    shouldCleanup = _hasActiveSession && _activeTcpClient == expectedClient;
                }

                if (shouldCleanup)
                {
                    _logger.Log($"[CallService] Разрыв TCP-соединения: {ex.Message}");
                    CleanupCallResources(notifyCallEnded: true);
                }
            }
        }

        private Task SendControlCommand(NetworkStream stream, string command)
        {
            byte[] data = Encoding.UTF8.GetBytes(command + "\n");
            lock (_tcpWriteLock)
            {
                stream.Write(data, 0, data.Length);
                stream.Flush();
            }
            return Task.CompletedTask;
        }
    }
}