using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using PeerUp.Interfaces;
using PeerUp.Services;
using MailKit;

namespace PeerUp.Services.Network
{
    public class EmailSettings
    {
        public string Host { get; set; } = "";
        public int Port { get; set; } = 465;
        public bool UseSsl { get; set; } = true;
        public string UserName { get; set; } = "";
        public string Password { get; set; } = "";
        public string FromName { get; set; } = "PeerUp";
    }

    public class EmailService : IEmailService
    {
        private readonly FileLogger _logger;
        private readonly EmailSettings _settings;

        public EmailService(FileLogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _settings = LoadSettings();
        }

        private sealed class SettingsRoot
        {
            public EmailSettings? Smtp { get; set; }
        }

        private static EmailSettings LoadSettings()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "emailsettings.json");
            if (!File.Exists(path))
                throw new FileNotFoundException($"Не найден конфиг почты: {path}");

            var json = File.ReadAllText(path);
            var root = JsonSerializer.Deserialize<SettingsRoot>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return root?.Smtp ?? throw new InvalidOperationException("В emailsettings.json нет секции Smtp");
        }

        public Task SendVerificationCodeAsync(string toEmail, string code)
        {
            var body = $"Твой код подтверждения PeerUp: {code}\n\nЕсли ты не регистрировался в PeerUp — просто игнорируй это письмо.";
            return SendAsync(toEmail, "Подтверждение регистрации PeerUp", body);
        }

        public Task SendNotificationAsync(string toEmail, string subject, string body)
            => SendAsync(toEmail, subject, body);

        private async Task SendAsync(string toEmail, string subject, string body)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_settings.FromName, _settings.UserName));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;
            message.Body = new TextPart("plain") { Text = body };

            try
            {
                using var client = new SmtpClient();
                client.Timeout = 15000;
                client.CheckCertificateRevocation = false;

                var options = (_settings.Port == 465 || _settings.UseSsl)
                    ? SecureSocketOptions.SslOnConnect
                    : SecureSocketOptions.StartTls;

                await client.ConnectAsync(_settings.Host, _settings.Port, options);

                if (!string.IsNullOrWhiteSpace(_settings.UserName))
                    await client.AuthenticateAsync(_settings.UserName, _settings.Password);

                await client.SendAsync(new SendRequest(message));
                await client.DisconnectAsync(true);

                _logger.Log($"[EmailService] Письмо отправлено на {toEmail}");
            }
            catch (Exception ex)
            {
                _logger.Log($"[EmailService] Ошибка отправки (to={toEmail}): {ex.Message}");
                throw;
            }
        }
    }
}