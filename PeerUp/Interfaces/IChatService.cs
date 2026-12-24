using PeerUp.Models;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // интерфейс чата
    public interface IChatService
    {
        // отправить сообщение
        Task SendMessageAsync(int requestId, int senderId, string content);
        // получить историю сообщений
        Task<List<ChatMessage>> GetMessagesAsync(int requestId);

        // Пометить прочитанными все входящие сообщения диалога для указанного читателя
        Task MarkAsReadAsync(int requestId, int readerId);

        // метод для картинок
        Task SendImageAsync(int requestId, int senderId, Stream imageStream, string fileName);
    }
}
