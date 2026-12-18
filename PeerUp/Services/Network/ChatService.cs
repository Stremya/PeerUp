using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Models;
using PeerUp.Services;

namespace PeerUp.Services.Network
{
    // реализация сервиса чата для отправки и загрузки сообщений по заявке
    public class ChatService : IChatService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        // конструктор принимает контекст базы данных и файловый логгер
        public ChatService(AppDbContext dbContext, FileLogger? logger = null)
        {
            _dbContext = dbContext;
            _logger = logger ?? new FileLogger();
        }

        // отправить новое сообщение в чат по конкретной заявке
        public async Task SendMessageAsync(int requestId, int senderId, string content)
        {
            // не отправляем пустые сообщения, чтобы не нарушать ограничение БД CK_ChatMessages_ContentNotEmpty
            if (string.IsNullOrWhiteSpace(content))
                return;

            try
            {
                // формирую объект нового сообщения
                var message = new ChatMessage
                {
                    RequestId = requestId,
                    SenderId = senderId,
                    Content = content.Trim(),
                    SendAt = DateTime.Now,
                    IsRead = false
                };

                // добавляю сообщение в таблицу ChatMessages и сохраняем изменения в БД
                await _dbContext.ChatMessages.AddAsync(message);
                await _dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // записываю ошибку в лог-файл и отладку при сбое сохранения сообщения
                string errorMessage = $"[ChatService] Ошибка при отправке сообщения (RequestId={requestId}, SenderId={senderId}): {ex.Message}";
                Console.WriteLine(errorMessage);
                Debug.WriteLine(errorMessage);
                _logger.Log(errorMessage);
                throw;
            }
        }

        // получить историю сообщений по ID заявки, отсортированную по времени отправки
        public async Task<List<ChatMessage>> GetMessagesAsync(int requestId)
        {
            try
            {
                // загружаю сообщения нужной заявки по возрастанию времени (от старых к новым)
                return await _dbContext.ChatMessages
                    .Where(m => m.RequestId == requestId)
                    .OrderBy(m => m.SendAt)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                // логирую ошибку и возвращаем пустой список, чтобы интерфейс чата не упал
                string errorMessage = $"[ChatService] Ошибка при загрузке сообщений (RequestId={requestId}): {ex.Message}";
                Console.WriteLine(errorMessage);
                Debug.WriteLine(errorMessage);
                _logger.Log(errorMessage);
                return new List<ChatMessage>();
            }
        }
    }
}
