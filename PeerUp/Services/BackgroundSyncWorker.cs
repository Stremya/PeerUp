using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PeerUp.Models;

namespace PeerUp.Services
{
    public class BackgroundSyncWorker : IDisposable
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly FileLogger _logger;
        private PeriodicTimer? _timer;
        private CancellationTokenSource? _cts;
        private Task? _workerTask;

        // Событие для подписки ViewModel (чтобы они узнавали об обновлениях)
        public event Action<SyncUpdatePayload>? OnDataUpdated;

        public BackgroundSyncWorker(IDbContextFactory<AppDbContext> dbContextFactory, FileLogger logger)
        {
            _dbContextFactory = dbContextFactory;
            _logger = logger;
        }

        public async Task StartAsync()
        {
            if (_workerTask != null) return; // Уже запущен

            _cts = new CancellationTokenSource();
            _timer = new PeriodicTimer(TimeSpan.FromSeconds(10)); // Обновлять каждые 10 секунд

            _workerTask = RunLoopAsync(_cts.Token);
            _logger.Log("[Worker] BackgroundSyncWorker запущен.");
        }

        public async Task StopAsync()
        {
            _cts?.Cancel();
            if (_workerTask != null)
            {
                try { await _workerTask; } catch (OperationCanceledException) { }
            }
            _logger.Log("[Worker] BackgroundSyncWorker остановлен.");
        }

        private async Task RunLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    bool hasMoreTicks = await _timer!.WaitForNextTickAsync(ct);
                    if (!hasMoreTicks)
                        break;

                    using var db = await _dbContextFactory.CreateDbContextAsync(ct);

                    _logger.Log("[Worker] Tick received. Querying DB...");

                    var pendingCounts = await db.BuddyRequests
                        .AsNoTracking()
                        .Where(r => r.Status == RequestStatus.Pending)
                        .GroupBy(r => r.ReceiverId)
                        .Select(g => new { UserId = g.Key, Count = g.Count() })
                        .ToListAsync(ct);

                    _logger.Log($"[Worker] Found {pendingCounts.Count} users with pending requests.");

                    var unreadMessages = await db.ChatMessages
                        .AsNoTracking()
                        .Where(m => !m.IsRead)
                        .Include(m => m.Request)
                        .ToListAsync(ct);

                    var unreadMap = unreadMessages
                        .GroupBy(m =>
                        {
                            if (m.Request == null) return -1;
                            if (m.SenderId == m.Request.SenderId) return m.Request.ReceiverId;
                            return m.Request.SenderId;
                        })
                        .Where(g => g.Key != -1)
                        .ToDictionary(
                            group => group.Key,
                            group => group.Count()
                        );

                    _logger.Log($"[Worker] Calculated Unread Map for {unreadMap.Count} users.");

                    // Лёгкий отпечаток изменений профилей и их связей (для синхронизации поиска/матчинга)
                    int profilesCount = await db.Profiles.AsNoTracking().CountAsync(ct);
                    int subjectsCount = await db.ProfileSubjects.AsNoTracking().CountAsync(ct);
                    int slotsCount = await db.AvailabilitySlots.AsNoTracking().CountAsync(ct);
                    string profilesFingerprint = $"{profilesCount}:{subjectsCount}:{slotsCount}";

                    OnDataUpdated?.Invoke(new SyncUpdatePayload
                    {
                        Timestamp = DateTime.Now,
                        PendingRequestsMap = pendingCounts.ToDictionary(x => x.UserId, x => x.Count),
                        UnreadMessagesMap = unreadMap,
                        ProfilesFingerprint = profilesFingerprint
                    });
                    _logger.Log("[Worker] Payload sent to listeners.");
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.Log($"[Worker] Ошибка в цикле: {ex.Message}");
                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                }
            }
        }

        public void Dispose()
        {
            _timer?.Dispose();
            _cts?.Dispose();
        }
    }

    // DTO для передачи данных в UI
    public class SyncUpdatePayload
    {
        public DateTime Timestamp { get; set; }
        public Dictionary<int, int> PendingRequestsMap { get; set; } = new();
        public Dictionary<int, int> UnreadMessagesMap { get; set; } = new();
        public string ProfilesFingerprint { get; set; } = string.Empty;
    }
}