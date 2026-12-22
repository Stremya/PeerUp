using System.Collections.Generic;
using System.Threading.Tasks;
using PeerUp.Models;

namespace PeerUp.Interfaces
{
    // Сервис административных действий (зона ответственности админа)
    public interface IAdminService
    {
        // Получить всех пользователей для поиска нарушителей
        Task<List<User>> GetAllUsersAsync();

        // Заблокировать/разблокировать пользователя вручную
        Task BlockUserAsync(int adminId, int userId, string reason);
        Task UnblockUserAsync(int adminId, int userId);

        // Изменить роль пользователя (повысить до модера или понизить до студента)
        Task ChangeUserRoleAsync(int adminId, int userId, UserRole newRole);

        Task<Subject?> AddSubjectAsync(int adminId, string name, string category);
        Task DeleteSubjectAsync(int adminId, int subjectId);
        Task<StudyGoal?> AddStudyGoalAsync(int adminId, string title);
        Task DeleteStudyGoalAsync(int adminId, int goalId);
    }
}