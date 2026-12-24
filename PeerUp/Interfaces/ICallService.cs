using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // интерфейс звонка
    public interface ICallService
    {
        event Action<string>? IncomingCallReceived; // Ip/Id входящего звонка
        event Action? CallEnded; // звонок завершен
        event Action<bool>? MicrophoneToggled; // статус микрофона

        Task StartOutgoingCallAsync(string targetIp, int port); // звонок на конкретный адрес
        Task AcceptIncomingCallAsync(); // принятие входящего звонка
        Task HangUpAsync(); // завершение активного звонка

        void ToggleMicrophone(bool enable); // управление микрофоном
        void ToggleCamera(bool enable); // управление камерой

        // получение последнего снятого кадра с камеры у себя, возращает jpeg байты
        Task<byte[]> GetLocalVideoFrameBytesAsync();

        bool IsInCall { get; } // статус соединения

        // последний принятый кадр от собеседника (JPEG)
        Task<byte[]> GetRemoteVideoFrameBytesAsync();
    }
}
