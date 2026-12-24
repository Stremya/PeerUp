using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Models;
using PeerUp.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace PeerUp.Services.Network
{
    // реализация сервиса чата для отправки и загрузки сообщений по заявке
    public class ChatService : IChatService
    {
        private readonly AppDbContext _dbContext;
        private readonly IFileStorageService _storage;
        private readonly FileLogger _logger;

        // конструктор принимает контекст базы данных и файловый логгер
        public ChatService(AppDbContext dbContext, IFileStorageService storage, FileLogger logger)
        {
            _dbContext = dbContext;
            _storage = storage;
            _logger = logger;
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
                // записываю ошибку в лог-файл при сбое сохранения сообщения
                _logger.Log($"[ChatService] Ошибка при отправке сообщения (RequestId={requestId}, SenderId={senderId}): {ex.Message}");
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
                // записываем ошибку в лог-файл и возвращаем пустой список, чтобы интерфейс чата не упал
                _logger.Log($"[ChatService] Ошибка при загрузке сообщений (RequestId={requestId}): {ex.Message}");
                return new List<ChatMessage>();
            }
        }
        // пометить прочитанными все входящие сообщения диалога для указанного читателя
        public async Task MarkAsReadAsync(int requestId, int readerId)
        {
            try
            {
                // одним UPDATE: чужие непрочитанные сообщения в диалоге
                int updated = await _dbContext.ChatMessages
                    .Where(m => m.RequestId == requestId
                                && m.SenderId != readerId
                                && !m.IsRead)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsRead, true));

                if (updated > 0)
                {
                    _logger.Log($"[ChatService] Помечено прочитанными {updated} сообщений (диалог {requestId}, читатель {readerId})");
                }
            }
            catch (Exception ex)
            {
                // записываю ошибку в лог-файл и пробрасываю наверх, как в SendMessageAsync, чтобы интерфейс чата мог обработать ошибку
                _logger.Log($"[ChatService] Ошибка при пометке прочитанными (RequestId={requestId}, ReaderId={readerId}): {ex.Message}");
                throw;
            }
        }

        public async Task SendImageAsync(int requestId, int senderId, Stream imageStream, string fileName)
        {
            // сохранение файлф на диск
            string savedPath = await _storage.SaveImageAsync(imageStream, fileName);

            // создание записи в БД
            var message = new ChatMessage
            {
                RequestId = requestId,
                SenderId = senderId,
                Content = "", // Текст пустой
                ImagePath = savedPath, // Сюда кладем имя файла
                SendAt = DateTime.UtcNow
            };

            await _dbContext.ChatMessages.AddAsync(message);
            await _dbContext.SaveChangesAsync();

            _logger.Log($"[Chat] Изображение {savedPath} отправлено в диалог {requestId}");
        }
    }
}
