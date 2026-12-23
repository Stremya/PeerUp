using System;
using PeerUp.Models;

namespace PeerUp.Models
{
    public enum TaskStatus : byte
    {
        Active = 0,      // Новая задача
        Completed = 1    // Выполнена
    }

    public class TaskItem
    {
        public int Id { get; set; }

        // Привязка к диалогу (заявке)
        public int RequestId { get; set; }
        public BuddyRequest? Request { get; set; }

        // Текст задачи
        public string Title { get; set; } = string.Empty;

        // Статус выполнения
        public TaskStatus Status { get; set; } = TaskStatus.Active;

        // Метаданные
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; } // Когда пометили выполненной

        // Кто создал задачу (для истории или фильтрации "мои задачи")
        public int CreatorUserId { get; set; }
        public User? CreatorUser { get; set; }
    }
}