using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // интерфейс отправки письма
    public interface IEmailService
    {
        // отправка писька подтверждения
        Task SendVerificationCodeAsync(string toEmail, string code);

        // отправить обычное письмо (на будущее)
        Task SendNotificationAsync(string toEmail, string subject, string body);
    }
}
