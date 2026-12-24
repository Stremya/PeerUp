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
    public class ModerationServiceFromDb : IModerationService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        public ModerationServiceFromDb(AppDbContext dbContext, FileLogger logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        // --- ЛОГИКА ПОЛЬЗОВАТЕЛЯ (ЖАЛОБА) ---
        public async Task<Complaint?> SubmitComplaintAsync(int reporterId, int reportedUserId, string reason)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) return null;

                if (reporterId == reportedUserId)
                {
                    _logger.Log($"[Mod] Попытка пожаловаться на самого себя (Id={reporterId})");
                    return null;
                }

                // Проверка: есть ли уже активная жалоба от этого репортера на этого юзера?
                var existing = await _dbContext.Complaints.AnyAsync(c =>
                    c.ReporterId == reporterId &&
                    c.ReportedUserId == reportedUserId &&
                    c.Status == ComplaintStatus.Pending);

                if (existing)
                {
                    _logger.Log($"[Mod] Жалоба уже существует ({reporterId} -> {reportedUserId})");
                    return null;
                }

                var complaint = new Complaint
                {
                    ReporterId = reporterId,
                    ReportedUserId = reportedUserId,
                    Reason = reason,
                    Status = ComplaintStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };

                await _dbContext.Complaints.AddAsync(complaint);
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Mod] Новая жалоба создана: Id={complaint.Id}, {reporterId} -> {reportedUserId}");
                return complaint;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Mod] Ошибка создания жалобы: {ex.Message}");
                throw;
            }
        }

        // --- ЛОГИКА МОДЕРАТОРА (СПИСОК И РЕШЕНИЯ) ---
        public async Task<List<Complaint>> GetComplaintsAsync(int moderatorId, ComplaintStatus? statusFilter = null)
        {
            // ПРОВЕРКА ПРАВ ДОСТУПА
            await EnsureModeratorRightsAsync(moderatorId);

            var query = _dbContext.Complaints.AsNoTracking().AsQueryable();

            if (statusFilter.HasValue)
                query = query.Where(c => c.Status == statusFilter.Value);

            return await query
                .Include(c => c.Reporter)
                    .ThenInclude(u => u!.Profile) // Имя репортера
                .Include(c => c.ReportedUser)
                    .ThenInclude(u => u!.Profile) // Имя нарушителя
                .Include(c => c.Moderator)       // Данные модератора
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();
        }

        public async Task ResolveComplaintAsync(int complaintId, int moderatorId, string comment, bool banUser)
        {
            await EnsureModeratorRightsAsync(moderatorId);

            var complaint = await _dbContext.Complaints.FindAsync(complaintId);
            if (complaint == null || complaint.Status != ComplaintStatus.Pending)
                throw new InvalidOperationException("Жалоба не найдена или уже обработана.");

            if (complaint.ReportedUserId == moderatorId)
                throw new InvalidOperationException("Нельзя рассматривать жалобу или блокировать самого себя.");

            complaint.Status = ComplaintStatus.Resolved;
            complaint.ModeratorComment = comment;
            complaint.ModeratorId = moderatorId;

            // Если нужно забанить нарушителя
            if (banUser)
            {
                var offender = await _dbContext.Users.FindAsync(complaint.ReportedUserId);
                if (offender != null)
                {
                    offender.IsBlocked = true;
                    _logger.Log($"[Mod] Пользователь {offender.Id} заблокирован модератором {moderatorId}");
                }
            }

            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Mod] Жалоба {complaintId} принята (бан: {banUser})");
        }

        public async Task RejectComplaintAsync(int complaintId, int moderatorId, string comment)
        {
            await EnsureModeratorRightsAsync(moderatorId);

            var complaint = await _dbContext.Complaints.FindAsync(complaintId);
            if (complaint == null || complaint.Status != ComplaintStatus.Pending)
                throw new InvalidOperationException("Жалоба не найдена или уже обработана.");

            if (complaint.ReportedUserId == moderatorId)
                throw new InvalidOperationException("Нельзя рассматривать жалобу или блокировать самого себя.");

            complaint.Status = ComplaintStatus.Rejected;
            complaint.ModeratorComment = comment;
            complaint.ModeratorId = moderatorId;

            await _dbContext.SaveChangesAsync();
            _logger.Log($"[Mod] Жалоба {complaintId} отклонена");
        }

        // --- ВСПОМОГАТЕЛЬНЫЙ МЕТОД ПРОВЕРКИ РОЛИ ---
        private async Task EnsureModeratorRightsAsync(int userId)
        {
            var user = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null)
                throw new UnauthorizedAccessException("Пользователь не найден.");

            if (user.Role != UserRole.Moder && user.Role != UserRole.Admin)
                throw new UnauthorizedAccessException("Недостаточно прав для модерации.");
        }
    }
}