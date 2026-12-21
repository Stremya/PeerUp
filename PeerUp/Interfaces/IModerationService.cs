using System.Collections.Generic;
using System.Threading.Tasks;
using PeerUp.Models;

namespace PeerUp.Interfaces
{
    // интерфейс модератора
    public interface IModerationService
    {
        // Пользователь жалуется на другого
        Task<Complaint?> SubmitComplaintAsync(int reporterId, int reportedUserId, string reason);

        // Модератор получает очередь жалоб (с фильтрами)
        Task<List<Complaint>> GetComplaintsAsync(int moderatorId, ComplaintStatus? statusFilter = null);

        // Принять жалобу (предупреждение или бан)
        Task ResolveComplaintAsync(int complaintId, int moderatorId, string comment, bool banUser);

        // Отклонить жалобу
        Task RejectComplaintAsync(int complaintId, int moderatorId, string comment);
    }
}