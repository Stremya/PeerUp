using PeerUp.Models;
using System.Collections.Generic;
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
    }
}
