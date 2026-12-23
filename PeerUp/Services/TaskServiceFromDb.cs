using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Models;

using TaskStatus = PeerUp.Models.TaskStatus;

namespace PeerUp.Services
{
    // Реализация сервиса для управления закрепленными задачами в чатах
    public class TaskServiceFromDb : ITaskService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        public TaskServiceFromDb(AppDbContext dbContext, FileLogger logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        // создание задачи в рамках конкретного диалога
        public async Task<TaskItem?> CreateTaskAsync(int requestId, int creatorUserId, string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Название задачи не может быть пустым.", nameof(title));

            try
            {
                // проверка существования заявки и участие пользователя в ней
                var request = await _dbContext.BuddyRequests
                    .FirstOrDefaultAsync(r => r.Id == requestId);

                if (request == null)
                {
                    _logger.Log($"[Tasks] Попытка создать задачу в несуществующей заявке {requestId}");
                    return null;
                }

                // Безопасность: Только отправитель или получатель могут создавать задачи
                if (request.SenderId != creatorUserId && request.ReceiverId != creatorUserId)
                {
                    _logger.Log($"[Tasks] Пользователь {creatorUserId} пытается создать задачу в чужой заявке {requestId}");
                    throw new UnauthorizedAccessException("Вы не являетесь участником этого диалога.");
                }

                // Создание объекта задачи
                var task = new TaskItem
                {
                    RequestId = requestId,
                    CreatorUserId = creatorUserId,
                    Title = title.Trim(),
                    Status = TaskStatus.Active,
                    CreatedAt = DateTime.UtcNow
                };

                await _dbContext.Tasks.AddAsync(task);
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Tasks] Задача '{task.Title}' создана пользователем {creatorUserId} в заявке {requestId}");
                return task;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Tasks] Ошибка при создании задачи: {ex.Message}");
                throw; // Пробрасываем ошибку дальше, чтобы VM могла показать toast
            }
        }

        // получение списка всех задач для конкретного диалога
        public async Task<List<TaskItem>> GetTasksForDialogAsync(int requestId)
        {
            try
            {
                return await _dbContext.Tasks
                    .Where(t => t.RequestId == requestId)
                    .OrderByDescending(t => t.CreatedAt)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.Log($"[Tasks] Ошибка при загрузке задач для диалога {requestId}: {ex.Message}");
                return new List<TaskItem>(); // Возвращаем пустой список вместо падения приложения
            }
        }

        // пометка задачи как выполненной
        public async Task<bool> CompleteTaskAsync(int taskId, int userId)
        {
            try
            {
                var task = await _dbContext.Tasks.FindAsync(taskId);

                if (task == null)
                {
                    _logger.Log($"[Tasks] Задача {taskId} не найдена для завершения");
                    return false;
                }

                // Проверка участия в диалоге (через связь Request -> User)
                // Нам нужно убедиться, что пользователь состоит в том же чате, где лежит задача
                var isParticipant = await CheckUserParticipationInTaskChatAsync(task.RequestId, userId);

                if (!isParticipant)
                {
                    _logger.Log($"[Tasks] Пользователь {userId} не имеет прав завершать задачу {taskId}");
                    throw new UnauthorizedAccessException("Нет прав на изменение этой задачи.");
                }

                // Если уже выполнена — ничего не делаем, возвращаем true (идемпотентность)
                if (task.Status == TaskStatus.Completed)
                    return true;

                task.Status = TaskStatus.Completed;
                task.CompletedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Tasks] Задача {taskId} ('{task.Title}') помечена как выполненная пользователем {userId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Tasks] Ошибка при завершении задачи {taskId}: {ex.Message}");
                return false;
            }
        }

        // удаление задачи
        public async Task<bool> DeleteTaskAsync(int taskId, int userId)
        {
            try
            {
                var task = await _dbContext.Tasks.FindAsync(taskId);
                if (task == null) return false;

                // Проверка прав: только создатель или второй участник могут удалить?
                // Для учебного проекта проще: любой участник диалога может удалить любую задачу в нем.
                var isParticipant = await CheckUserParticipationInTaskChatAsync(task.RequestId, userId);

                if (!isParticipant)
                {
                    throw new UnauthorizedAccessException("Нет прав на удаление этой задачи.");
                }

                _dbContext.Tasks.Remove(task);
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Tasks] Задача {taskId} удалена пользователем {userId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Tasks] Ошибка при удалении задачи {taskId}: {ex.Message}");
                return false;
            }
        }

        // Вспомогательный метод для проверки, является ли пользователь частью диалога
        private async Task<bool> CheckUserParticipationInTaskChatAsync(int requestId, int userId)
        {
            var exists = await _dbContext.BuddyRequests.AnyAsync(r =>
                r.Id == requestId &&
                (r.SenderId == userId || r.ReceiverId == userId));

            return exists;
        }
    }
}