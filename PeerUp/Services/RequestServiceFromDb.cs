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
    // Реальная работа с заявками через базу данных
    public class RequestServiceFromDb : IRequestService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        // конструктор
        public RequestServiceFromDb(AppDbContext dbContext, FileLogger logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        // Отправить заявку
        public async Task<BuddyRequest?> SendRequestAsync(int senderId, int receiverId)
        {
            try
            {
                // Себе заявку отправлять нельзя
                if (senderId == receiverId)
                {
                    _logger.Log($"[Requests] Попытка отправить заявку самому себе (UserId={senderId})");
                    return null;
                }

                // Защита от дублей: активная заявка в ЛЮБУЮ сторону уже есть
                if (await HasActiveRequestAsync(senderId, receiverId))
                {
                    _logger.Log($"[Requests] Заявка между {senderId} и {receiverId} уже существует");
                    return null;
                }

                var request = new BuddyRequest
                {
                    SenderId = senderId,
                    ReceiverId = receiverId,
                    Status = RequestStatus.Pending
                };

                await _dbContext.BuddyRequests.AddAsync(request);
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Requests] Заявка создана: {senderId} -> {receiverId} (Id={request.Id})");
                return request;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Requests] Ошибка отправки заявки: {ex.Message}");
                throw;
            }
        }

        // Входящие: ожидающие ответа + принятые 
        public async Task<List<BuddyRequest>> GetIncomingRequestsAsync(int userId)
        {
            try
            {
                return await _dbContext.BuddyRequests
                    .Where(r => r.ReceiverId == userId && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted)) // пример условия
                                                                                             // ВЕТКА SENDER
                                                                                             // ВЕТКА SENDER (Предметы + Категории)
                    .Include(r => r.Sender!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.Subject!)
                                    .ThenInclude(subj => subj.Category)
                    // ВЕТКА SENDER (Цели обучения)
                    .Include(r => r.Sender!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.StudyGoal)
                    // ВЕТКА SENDER (Слоты)
                    .Include(r => r.Sender!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.AvailabilitySlots!)

                    // ВЕТКА RECEIVER (Предметы + Категории)
                    .Include(r => r.Receiver!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.Subject!)
                                    .ThenInclude(subj => subj.Category)
                    // ВЕТКА RECEIVER (Цели обучения)
                    .Include(r => r.Receiver!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.StudyGoal)
                    // ВЕТКА RECEIVER (Слоты)
                    .Include(r => r.Receiver!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.AvailabilitySlots)

                    .AsSplitQuery()
                    .OrderByDescending(r => r.CreatedAt)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.Log($"[Requests] Ошибка загрузки входящих (UserId={userId}): {ex.Message}");
                throw;
            }
        }

        // Исходящие: все статусы 
        public async Task<List<BuddyRequest>> GetOutgoingRequestsAsync(int userId)
        {
            try
            {
                return await _dbContext.BuddyRequests
                    .Where(r => r.SenderId == userId) // пример условия
                                                                                             // ВЕТКА SENDER
                                                                                             // ВЕТКА SENDER (Предметы + Категории)
                    .Include(r => r.Sender!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.Subject!)
                                    .ThenInclude(subj => subj.Category)
                    // ВЕТКА SENDER (Цели обучения)
                    .Include(r => r.Sender!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.StudyGoal)
                    // ВЕТКА SENDER (Слоты)
                    .Include(r => r.Sender!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.AvailabilitySlots!)

                    // ВЕТКА RECEIVER (Предметы + Категории)
                    .Include(r => r.Receiver!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.Subject!)
                                    .ThenInclude(subj => subj.Category)
                    // ВЕТКА RECEIVER (Цели обучения)
                    .Include(r => r.Receiver!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.ProfileSubjects)
                                .ThenInclude(ps => ps.StudyGoal)
                    // ВЕТКА RECEIVER (Слоты)
                    .Include(r => r.Receiver!)
                        .ThenInclude(u => u.Profile!)
                            .ThenInclude(p => p.AvailabilitySlots)

                    .AsSplitQuery()
                    .OrderByDescending(r => r.CreatedAt)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.Log($"[Requests] Ошибка загрузки исходящих (UserId={userId}): {ex.Message}");
                throw;
            }
        }

        // Принять заявку
        public async Task AcceptRequestAsync(int requestId)
        {
            try
            {
                var request = await _dbContext.BuddyRequests.FindAsync(requestId);
                if (request == null || request.Status != RequestStatus.Pending)
                    throw new InvalidOperationException("Заявка не найдена или уже обработана.");

                request.Status = RequestStatus.Accepted;
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Requests] Заявка {requestId} принята");
            }
            catch (Exception ex)
            {
                _logger.Log($"[Requests] Ошибка принятия заявки {requestId}: {ex.Message}");
                throw;
            }
        }

        // Отклонить заявку
        public async Task RejectRequestAsync(int requestId)
        {
            try
            {
                var request = await _dbContext.BuddyRequests.FindAsync(requestId);
                if (request == null || request.Status != RequestStatus.Pending)
                    throw new InvalidOperationException("Заявка не найдена или уже обработана.");

                request.Status = RequestStatus.Rejected;
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Requests] Заявка {requestId} отклонена");
            }
            catch (Exception ex)
            {
                _logger.Log($"[Requests] Ошибка отклонения заявки {requestId}: {ex.Message}");
                throw;
            }
        }

        // Отменить свою исходящую заявку
        public async Task CancelRequestAsync(int requestId)
        {
            try
            {
                var request = await _dbContext.BuddyRequests.FindAsync(requestId);
                if (request == null || request.Status != RequestStatus.Pending)
                    throw new InvalidOperationException("Отменить можно только заявку, ожидающую ответа.");

                _dbContext.BuddyRequests.Remove(request);
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Requests] Заявка {requestId} отменена отправителем");
            }
            catch (Exception ex)
            {
                _logger.Log($"[Requests] Ошибка отмены заявки {requestId}: {ex.Message}");
                throw;
            }
        }

        // Есть ли активная заявка между парой 
        public async Task<bool> HasActiveRequestAsync(int userA, int userB)
        {
            return await _dbContext.BuddyRequests.AnyAsync(r =>
                ((r.SenderId == userA && r.ReceiverId == userB) ||
                 (r.SenderId == userB && r.ReceiverId == userA)) &&
                (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted));
        }
    }
}