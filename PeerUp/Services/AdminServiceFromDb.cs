using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.Services
{
    public class AdminServiceFromDb : IAdminService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        public AdminServiceFromDb(AppDbContext dbContext, FileLogger logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            return await _dbContext.Users
                .Include(u => u.Profile)
                .OrderBy(u => u.Email)
                .ToListAsync();
        }

        public async Task BlockUserAsync(int adminId, int userId, string reason)
        {
            await EnsureAdminRightsAsync(adminId);

            var user = await _dbContext.Users.FindAsync(userId);
            if (user == null) throw new ArgumentException("Пользователь не найден.");
            if (user.Role == UserRole.Admin) throw new InvalidOperationException("Нельзя заблокировать администратора.");

            user.IsBlocked = true;
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Пользователь {userId} заблокирован админом {adminId}. Причина: {reason}");
        }

        public async Task UnblockUserAsync(int adminId, int userId)
        {
            await EnsureAdminRightsAsync(adminId);

            var user = await _dbContext.Users.FindAsync(userId);
            if (user == null) throw new ArgumentException("Пользователь не найден.");

            user.IsBlocked = false;
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Пользователь {userId} разблокирован админом {adminId}");
        }

        public async Task ChangeUserRoleAsync(int adminId, int userId, UserRole newRole)
        {
            await EnsureAdminRightsAsync(adminId);

            var user = await _dbContext.Users.FindAsync(userId);
            if (user == null) throw new ArgumentException("Пользователь не найден.");

            // Защита от самопонижения или повышения себя же
            if (user.Id == adminId && newRole != UserRole.Admin)
                throw new InvalidOperationException("Нельзя изменить свою собственную роль.");

            user.Role = newRole;
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Роль пользователя {userId} изменена на {newRole} админом {adminId}");
        }

        private async Task EnsureAdminRightsAsync(int userId)
        {
            var user = await _dbContext.Users.FindAsync(userId);
            if (user?.Role != UserRole.Admin)
                throw new UnauthorizedAccessException("Только администратор может выполнять это действие.");
        }

        public async Task<Subject?> AddSubjectAsync(int adminId, string name, string category)
        {
            await EnsureAdminRightsAsync(adminId);
            name = name.Trim();
            category = category.Trim();
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(category))
                return null;

            var exists = await _dbContext.Subjects.AnyAsync(s => s.Name == name);
            if (exists) return null;

            var subject = new Subject { Name = name, Category = category };
            await _dbContext.Subjects.AddAsync(subject);
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Предмет '{name}' добавлен админом {adminId}");
            return subject;
        }

        public async Task DeleteSubjectAsync(int adminId, int subjectId)
        {
            await EnsureAdminRightsAsync(adminId);
            var inUse = await _dbContext.ProfileSubjects.AnyAsync(ps => ps.SubjectId == subjectId);
            if (inUse)
                throw new InvalidOperationException("Предмет используется в профилях студентов — удаление запрещено.");

            var subject = await _dbContext.Subjects.FindAsync(subjectId);
            if (subject == null) return;
            _dbContext.Subjects.Remove(subject);
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Предмет '{subject.Name}' удалён админом {adminId}");
        }

        public async Task<StudyGoal?> AddStudyGoalAsync(int adminId, string title)
        {
            await EnsureAdminRightsAsync(adminId);
            title = title.Trim();
            if (string.IsNullOrEmpty(title)) return null;

            var exists = await _dbContext.StudyGoals.AnyAsync(g => g.Title == title);
            if (exists) return null;

            var goal = new StudyGoal { Title = title };
            await _dbContext.StudyGoals.AddAsync(goal);
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Цель '{title}' добавлена админом {adminId}");
            return goal;
        }

        public async Task DeleteStudyGoalAsync(int adminId, int goalId)
        {
            await EnsureAdminRightsAsync(adminId);
            var inUse = await _dbContext.ProfileSubjects.AnyAsync(ps => ps.GoalId == goalId);
            if (inUse)
                throw new InvalidOperationException("Цель используется в профилях студентов — удаление запрещено.");

            var goal = await _dbContext.StudyGoals.FindAsync(goalId);
            if (goal == null) return;
            _dbContext.StudyGoals.Remove(goal);
            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Admin] Цель '{goal.Title}' удалена админом {adminId}");
        }
    }
}