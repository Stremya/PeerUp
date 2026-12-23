using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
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
            // Пока токен не отменен
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    // ожидание следующего тика. 
                    // Если ct отменен во время ожидания, метод вернет false или бросит OperationCanceledException.
                    bool hasMoreTicks = await _timer!.WaitForNextTickAsync(ct);

                    if (!hasMoreTicks)
                        break; // Таймер закончил работу или был остановлен

                    using var db = await _dbContextFactory.CreateDbContextAsync(ct);

                    // --- ЛОГИРОВАНИЕ ДИАГНОСТИКИ ---
                    _logger.Log("[Worker] Tick received. Querying DB...");

                    // --- Логика сбора данных ---
                    var pendingCounts = await db.BuddyRequests
                        .Where(r => r.Status == RequestStatus.Pending)
                        .GroupBy(r => r.ReceiverId)
                        .Select(g => new { UserId = g.Key, Count = g.Count() })
                        .ToListAsync(ct);

                    _logger.Log($"[Worker] Found {pendingCounts.Count} users with pending requests.");

                    // Загрузка непрочитанные сообщения вместе с информацией о заявке (чтобы знать участников)
                    var unreadMessages = await db.ChatMessages
                        .Where(m => !m.IsRead)
                        .Include(m => m.Request) // Обязательно подтягиваем Request, чтобы видеть Sender/Receiver
                        .ToListAsync(ct);

                    // Группируем на стороне клиента (C#), так как структура данных требует логики "кто кому пишет"
                    var unreadMap = unreadMessages
                        .GroupBy(m =>
                        {
                            // Определяем получателя dynamically
                            if (m.Request == null) return -1; // Защита от битых данных

                            // Если автор сообщения (SenderId) это Sender заявки, то получатель — Receiver
                            if (m.SenderId == m.Request.SenderId) return m.Request.ReceiverId;

                            // Иначе (автор — Receiver), получатель — Sender
                            return m.Request.SenderId;
                        })
                        .Where(g => g.Key != -1) // Отбрасываем мусор
                        .ToDictionary(
                            group => group.Key,       // UserId получателя
                            group => group.Count()    // Количество непрочитанных
                        );

                    _logger.Log($"[Worker] Calculated Unread Map for {unreadMap.Count} users.");

                    // отправка результата слушателям
                    OnDataUpdated?.Invoke(new SyncUpdatePayload
                    {
                        Timestamp = DateTime.Now,
                        PendingRequestsMap = pendingCounts.ToDictionary(x => x.UserId, x => x.Count),
                        UnreadMessagesMap = unreadMap
                    });
                    _logger.Log("[Worker] Payload sent to listeners.");
                }
                catch (OperationCanceledException)
                {
                    // Штатное завершение при остановке приложения
                    break;
                }
                catch (Exception ex)
                {
                    _logger.Log($"[Worker] Ошибка в цикле: {ex.Message}");

                    // небольшая пауза перед следующей попыткой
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
    }
}
