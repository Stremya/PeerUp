using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using PeerUp.Interfaces;
using PeerUp.Services;

namespace PeerUp.Services.Network // поля, события, конструктор и общий контекст
{
    public partial class CallService : ICallService, IDisposable
    {
        private readonly FileLogger _logger;

        private readonly object _cameraLock = new();
        private readonly object _connectionLock = new();
        private readonly object _tcpWriteLock = new();

        private readonly ImageEncodingParam _jpegEncodingParam = new(ImwriteFlags.JpegQuality, 60);

        private TcpListener? _tcpListener;
        private TcpClient? _activeTcpClient;
        private NetworkStream? _activeStream;
        private StreamReader? _streamReader;

        private UdpClient? _mediaUdpClient;
        private IPEndPoint? _remoteMediaEndPoint;
        private int? _pendingRemoteMediaPort;

        private readonly int _localMediaPort;
        private readonly bool _strictUdpSourceCheck;

        private VideoCapture? _videoCapture;
        private CancellationTokenSource? _callCts;

        private volatile bool _isInCall;
        private volatile bool _hasActiveSession;
        private volatile bool _isMicEnabled = true;
        private volatile bool _isCameraEnabled = true;
        private int _disposed;

        private readonly int _listenPort;
        private byte[]? _lastRemoteVideoFrame;

        private const byte PacketTypeAudio = 0x01;
        private const byte PacketTypeVideo = 0x02;

        public event Action<string>? IncomingCallReceived;
        public event Action? CallEnded;
        public event Action<bool>? MicrophoneToggled;

        public bool IsInCall => _isInCall;

        public CallService(FileLogger logger, int listenPort = 5050, int? localMediaPort = null, bool strictUdpSourceCheck = false)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _listenPort = listenPort;
            _localMediaPort = localMediaPort ?? 0;
            _strictUdpSourceCheck = strictUdpSourceCheck;
            StartListeningForIncomingCalls(_listenPort);
        }

        public void ToggleMicrophone(bool enable)
        {
            _isMicEnabled = enable;
            MicrophoneToggled?.Invoke(_isMicEnabled);
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

            CleanupCallResources(notifyCallEnded: false);

            var listener = Interlocked.Exchange(ref _tcpListener, null);
            try { listener?.Stop(); }
            catch { }
        }
    }
}