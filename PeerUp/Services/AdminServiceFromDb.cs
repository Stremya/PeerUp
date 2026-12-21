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
    }
}