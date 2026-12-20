using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;

namespace PeerUp.Services.Network // видео через OpenCV и UDP
{
    public partial class CallService
    {
        public void ToggleCamera(bool enable)
        {
            _isCameraEnabled = enable;

            if (!enable)
            {
                lock (_cameraLock)
                {
                    _videoCapture?.Release();
                    _videoCapture?.Dispose();
                    _videoCapture = null;
                }
            }

            _logger.Log($"[CallService] Камера {(enable ? "включена" : "выключена")}.");
        }

        public Task<byte[]> GetLocalVideoFrameBytesAsync()
        {
            if (!_isCameraEnabled || Volatile.Read(ref _disposed) != 0)
                return Task.FromResult(Array.Empty<byte>());

            return Task.Run(() =>
            {
                lock (_cameraLock)
                {
                    try
                    {
                        if (_videoCapture == null || !_videoCapture.IsOpened())
                        {
                            _videoCapture = new VideoCapture(0);
                            _videoCapture.Set(VideoCaptureProperties.FrameWidth, 320);
                            _videoCapture.Set(VideoCaptureProperties.FrameHeight, 240);
                        }

                        if (!_videoCapture.IsOpened())
                            return Array.Empty<byte>();

                        using var frame = new Mat();
                        if (!_videoCapture.Read(frame) || frame.Empty())
                            return Array.Empty<byte>();

                        Cv2.ImEncode(".jpg", frame, out byte[]? jpegBytes, _jpegEncodingParam);
                        return jpegBytes ?? Array.Empty<byte>();
                    }
                    catch (Exception ex)
                    {
                        _logger.Log($"[CallService] Ошибка захвата видео: {ex.Message}");
                        return Array.Empty<byte>();
                    }
                }
            });
        }
        public Task<byte[]> GetRemoteVideoFrameBytesAsync()
        {
            byte[]? frame = Volatile.Read(ref _lastRemoteVideoFrame);
            return Task.FromResult(frame ?? Array.Empty<byte>());
        }

        private void StartVideoLoop()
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
            _ = Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested && _isInCall)
                    {
                        if (_isCameraEnabled)
                        {
                            byte[] frameBytes = await GetLocalVideoFrameBytesAsync();
                            if (frameBytes.Length > 0)
                            {
                                var client = Volatile.Read(ref _mediaUdpClient);
                                IPEndPoint? target;
                                lock (_connectionLock)
                                {
                                    target = _remoteMediaEndPoint;
                                }

                                if (client != null && target != null)
                                {
                                    byte[] packet = new byte[frameBytes.Length + 1];
                                    packet[0] = PacketTypeVideo;
                                    Buffer.BlockCopy(frameBytes, 0, packet, 1, frameBytes.Length);

                                    if (packet.Length <= 65507)
                                    {
                                        await client.SendAsync(packet, packet.Length, target);
                                    }
                                }
                            }
                        }
                        await Task.Delay(33, token);
                    }
                }
                catch (OperationCanceledException) { }
                catch (ObjectDisposedException) { }
                catch (Exception ex)
                {
                    _logger.Log($"[CallService] Ошибка в цикле видео: {ex.Message}");
                }
            }, token);
        }
    }
}