using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace PeerUp.Services.Network // остановка потоков, закрытие сокетов и Dispose
{
    public partial class CallService
    {
        private static async Task<IPEndPoint> ResolveRemoteEndPointAsync(string remoteHost, int mediaPort)
        {
            IPAddress? remoteAddress;
            if (!IPAddress.TryParse(remoteHost, out remoteAddress) || remoteAddress is null)
            {
                var hostEntry = await Dns.GetHostEntryAsync(remoteHost);
                remoteAddress = hostEntry.AddressList
                    .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork)
                    ?? hostEntry.AddressList.FirstOrDefault();
            }

            if (remoteAddress is null)
            {
                throw new InvalidOperationException($"Не удалось определить IP-адрес для '{remoteHost}'.");
            }

            return new IPEndPoint(remoteAddress, mediaPort);
        }

        private static void CancelAndDisposeCts(CancellationTokenSource? cts)
        {
            if (cts == null) return;
            try { cts.Cancel(); }
            catch (ObjectDisposedException) { }
            try { cts.Dispose(); }
            catch (ObjectDisposedException) { }
        }

        private static void CloseAndDisposeUdp(UdpClient? udp)
        {
            if (udp == null) return;
            try { udp.Close(); }
            catch { }
            try { udp.Dispose(); }
            catch { }
        }

        private void CleanupMediaOnly()
        {
            var cts = Interlocked.Exchange(ref _callCts, null);
            CancelAndDisposeCts(cts);

            var udp = Interlocked.Exchange(ref _mediaUdpClient, null);
            CloseAndDisposeUdp(udp);

            lock (_connectionLock)
            {
                _remoteMediaEndPoint = null;
                _pendingRemoteMediaPort = null;
            }
            Volatile.Write(ref _lastRemoteVideoFrame, null);
        }

        private void CleanupCallResources(bool notifyCallEnded = true)
        {
            bool wasActive;
            Action? callEndedHandler = null;

            lock (_connectionLock)
            {
                wasActive = _hasActiveSession;
                _isInCall = false;
                _hasActiveSession = false;

                _streamReader?.Dispose();
                _streamReader = null;

                _activeStream?.Close();
                _activeStream?.Dispose();
                _activeStream = null;

                _activeTcpClient?.Close();
                _activeTcpClient?.Dispose();
                _activeTcpClient = null;

                if (wasActive && notifyCallEnded)
                {
                    callEndedHandler = CallEnded;
                }
            }

            CleanupMediaOnly();

            lock (_cameraLock)
            {
                _videoCapture?.Release();
                _videoCapture?.Dispose();
                _videoCapture = null;
            }

            // Строго вне _connectionLock, чтобы в UI/ViewModel не словили дедлок
            callEndedHandler?.Invoke();
        }
    }
}