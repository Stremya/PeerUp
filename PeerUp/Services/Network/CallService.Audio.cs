using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Silk.NET.OpenAL;
using Silk.NET.OpenAL.Extensions.EXT;

namespace PeerUp.Services.Network // звук через OpenAL и UDP
{
    public partial class CallService
    {
        private void StartAudioLoop()
        {
            var cts = Volatile.Read(ref _callCts);
            var udpClient = Volatile.Read(ref _mediaUdpClient);
            IPEndPoint? endpoint;
            lock (_connectionLock)
            {
                endpoint = _remoteMediaEndPoint;
            }

            if (cts == null || udpClient == null || endpoint == null)
                return;

            CancellationToken token = cts.Token;

            _ = Task.Run(() =>
            {
                try
                {
                    unsafe
                    {
                        using var alc = ALContext.GetApi();
                        using var al = AL.GetApi();

                        Device* captureDevice = null;
                        try
                        {
                            const int sampleRate = 16000;
                            const int samplesPerBuffer = 480; // 30 мс: 961 байт с заголовком, влезает в MTU
                            const int bytesPerBuffer = samplesPerBuffer * 2;

                            if (!alc.TryGetExtension<Capture>(null, out var capture))
                            {
                                _logger.Log("[CallService] Расширение захвата OpenAL недоступно.");
                                return;
                            }

                            captureDevice = capture.CaptureOpenDevice(null, sampleRate, BufferFormat.Mono16, samplesPerBuffer * 4);
                            if (captureDevice == null)
                            {
                                _logger.Log("[CallService] Микрофон недоступен.");
                                return;
                            }

                            capture.CaptureStart(captureDevice);
                            byte[] audioBuffer = new byte[bytesPerBuffer];

                            while (!token.IsCancellationRequested && _isInCall)
                            {
                                int availableSamples = 0;
                                capture.GetContextProperty(captureDevice, GetCaptureContextInteger.CaptureSamples, 1, &availableSamples);

                                if (availableSamples >= samplesPerBuffer)
                                {
                                    fixed (byte* ptr = audioBuffer)
                                    {
                                        capture.CaptureSamples(captureDevice, (void*)ptr, samplesPerBuffer);
                                    }

                                    if (_isMicEnabled)
                                    {
                                        var client = Volatile.Read(ref _mediaUdpClient);
                                        IPEndPoint? target;
                                        lock (_connectionLock)
                                        {
                                            target = _remoteMediaEndPoint;
                                        }

                                        if (client != null && target != null)
                                        {
                                            byte[] packet = new byte[bytesPerBuffer + 1];
                                            packet[0] = PacketTypeAudio;
                                            Buffer.BlockCopy(audioBuffer, 0, packet, 1, bytesPerBuffer);

                                            client.Send(packet, packet.Length, target);
                                        }
                                    }
                                }
                                else
                                {
                                    Thread.Sleep(10);
                                }
                            }
                        }
                        catch (ObjectDisposedException) { }
                        catch (Exception ex)
                        {
                            _logger.Log($"[CallService] Ошибка захвата звука: {ex.Message}");
                        }
                        finally
                        {
                            if (captureDevice != null)
                            {
                                if (alc.TryGetExtension<Capture>(null, out var capture))
                                {
                                    capture.CaptureStop(captureDevice);
                                    capture.CaptureCloseDevice(captureDevice);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Log($"[CallService] Критическая ошибка аудиопотока: {ex.Message}");
                }
            }, token);

            _ = Task.Run(() =>
            {
                try
                {
                    unsafe
                    {
                        using var alc = ALContext.GetApi();
                        using var al = AL.GetApi();

                        Device* playbackDevice = null;
                        Context* context = null;
                        uint source = 0;
                        const int poolSize = 20;
                        uint[] bufferPool = new uint[poolSize];
                        bool buffersGenerated = false;

                        try
                        {
                            playbackDevice = alc.OpenDevice(null);
                            if (playbackDevice == null)
                            {
                                _logger.Log("[CallService] Устройство воспроизведения OpenAL недоступно.");
                                return;
                            }

                            context = alc.CreateContext(playbackDevice, null);
                            alc.MakeContextCurrent(context);

                            source = al.GenSource();
                            const int sampleRate = 16000;

                            fixed (uint* poolPtr = bufferPool)
                            {
                                al.GenBuffers(poolSize, poolPtr);
                            }
                            buffersGenerated = true;

                            int currentBufferIndex = 0;
                            int queuedBuffers = 0;
                            IPEndPoint anyEndPoint = new IPEndPoint(IPAddress.Any, 0);

                            while (!token.IsCancellationRequested && _isInCall)
                            {
                                al.GetSourceProperty(source, GetSourceInteger.BuffersProcessed, out int processed);
                                while (processed > 0)
                                {
                                    uint recycledBuffer = 0;
                                    al.SourceUnqueueBuffers(source, 1, &recycledBuffer);
                                    queuedBuffers--;
                                    processed--;
                                }

                                try
                                {
                                    var client = Volatile.Read(ref _mediaUdpClient);
                                    if (client != null)
                                    {
                                        byte[] rawData = client.Receive(ref anyEndPoint);

                                        if (_strictUdpSourceCheck)
                                        {
                                            IPEndPoint? expected;
                                            lock (_connectionLock) { expected = _remoteMediaEndPoint; }
                                            if (expected != null && !anyEndPoint.Address.Equals(expected.Address))
                                                continue;
                                        }

                                        if (rawData.Length > 1 && rawData[0] == PacketTypeAudio)
                                        {
                                            byte[] pcmData = new byte[rawData.Length - 1];
                                            Buffer.BlockCopy(rawData, 1, pcmData, 0, pcmData.Length);

                                            if (queuedBuffers < poolSize)
                                            {
                                                uint bufferId = bufferPool[currentBufferIndex];
                                                currentBufferIndex = (currentBufferIndex + 1) % poolSize;

                                                fixed (byte* ptr = pcmData)
                                                {
                                                    al.BufferData(bufferId, BufferFormat.Mono16, ptr, pcmData.Length, sampleRate);
                                                }

                                                al.SourceQueueBuffers(source, 1, &bufferId);
                                                queuedBuffers++;

                                                al.GetSourceProperty(source, GetSourceInteger.SourceState, out int state);
                                                if (state != (int)SourceState.Playing)
                                                {
                                                    al.SourcePlay(source);
                                                }
                                            }
                                        }
                                        else if (rawData.Length > 1 && rawData[0] == PacketTypeVideo)
                                        {
                                            byte[] videoFrame = new byte[rawData.Length - 1];
                                            Buffer.BlockCopy(rawData, 1, videoFrame, 0, videoFrame.Length);
                                            Volatile.Write(ref _lastRemoteVideoFrame, videoFrame);
                                        }
                                    }
                                }
                                catch (ObjectDisposedException)
                                {
                                    break;
                                }
                                catch (SocketException)
                                {
                                    Thread.Sleep(10);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.Log($"[CallService] Ошибка воспроизведения звука: {ex.Message}");
                        }
                        finally
                        {
                            try
                            {
                                if (source != 0)
                                {
                                    al.SourceStop(source);
                                    al.DeleteSource(source);
                                }

                                if (buffersGenerated)
                                {
                                    fixed (uint* poolPtr = bufferPool)
                                    {
                                        al.DeleteBuffers(poolSize, poolPtr);
                                    }
                                }

                                if (context != null)
                                {
                                    alc.MakeContextCurrent(null);
                                    alc.DestroyContext(context);
                                }
                                if (playbackDevice != null)
                                {
                                    alc.CloseDevice(playbackDevice);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Log($"[CallService] Критическая ошибка аудиопотока: {ex.Message}");
                }
            }, token);

        }
    }
}