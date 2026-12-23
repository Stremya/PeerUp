using System.Collections.Generic;
using System.Threading.Tasks;
using PeerUp.Models;

namespace PeerUp.Interfaces
{
    public interface ITaskService
    {
        // Создать новую закрепленную задачу
        Task<TaskItem?> CreateTaskAsync(int requestId, int creatorUserId, string title);

        // Получить список активных задач для конкретного диалога
        Task<List<TaskItem>> GetTasksForDialogAsync(int requestId);

        // Пометить задачу как выполненную
        Task<bool> CompleteTaskAsync(int taskId, int userId);

        // Удалить задачу (если передумали закреплять)
        Task<bool> DeleteTaskAsync(int taskId, int userId);
    }
}