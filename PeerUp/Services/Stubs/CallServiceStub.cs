using PeerUp.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Services.Stubs
{
    // заглушка реализации интерфейса звонка
    public class CallServiceStub : ICallService
    {
        public event Action<string>? IncomingCallReceived; // Ip/Id входящего звонка
        public event Action? CallEnded; // звонок завершен
        public event Action<bool>? MicrophoneToggled; // статус микрофона

        public bool IsInCall => false;

        public void ToggleMicrophone(bool enable) { }
        public void ToggleCamera(bool enable) { }

        public Task<byte[]> GetLocalVideoFrameBytesAsync()
            => Task.FromResult(Array.Empty<byte>());

        public Task StartOutgoingCallAsync(string targetIp, int port) => Task.CompletedTask; // звонок на конкретный адрес
        public Task AcceptIncomingCallAsync() => Task.CompletedTask;// принятие входящего звонка
        public Task HangUpAsync() => Task.CompletedTask; // завершение активного звонка

        public Task<byte[]> GetRemoteVideoFrameBytesAsync()
            => Task.FromResult(Array.Empty<byte>());
    }
}
