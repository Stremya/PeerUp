using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // интерфейс отправки заявки 
    public interface IRequestService
    {
        // Отправить заявку напарнику
        Task<BuddyRequest?> SendRequestAsync(int senderId, int receiverId, int matchScore);

        // Получить все ВХОДЯЩИЕ заявки пользователя (те, которые ждут его ответа)
        Task<List<BuddyRequest>> GetIncomingRequestsAsync(int userId);

        // Получить все ИСХОДЯЩИЕ заявки пользователя (те, которые он отправил)
        Task<List<BuddyRequest>> GetOutgoingRequestsAsync(int userId);

        // Принять заявку (меняет статус на Accepted, создает чат?)
        Task AcceptRequestAsync(int requestId);

        // Отклонить заявку (меняет статус на Rejected)
        Task RejectRequestAsync(int requestId);

        // Опционально: Проверить, есть ли уже активная заявка между двумя юзерами
        // Чтобы не спамить кнопкой "Заявка" повторно
        Task<bool> HasActiveRequestAsync(int userA, int userB);

        // Отменить свою исходящую заявку (пока она Pending)
        Task CancelRequestAsync(int requestId);
    }
}
