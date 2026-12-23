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
    // Реализация сервиса поиска через базу данных и движок матчинга
    public class SearchServiceFromDb : ISearchService
    {
        private readonly AppDbContext _dbContext;
        private readonly IMatchingEngine _matchingEngine;
        private readonly FileLogger _logger;

        public SearchServiceFromDb(AppDbContext dbContext, IMatchingEngine matchingEngine, FileLogger logger)
        {
            _dbContext = dbContext;
            _matchingEngine = matchingEngine;
            _logger = logger;
        }

        // получение списка рекомендованных кандидатов для текущего пользователя
        public async Task<List<MatchResult>> GetRecommendedCandidatesAsync(int currentUserId)
        {
            try
            {
                var currentUser = await _dbContext.Users
                    .Include(u => u.Profile!) // 1. Грузим профиль
                        .ThenInclude(p => p.ProfileSubjects) // 2. Внутри профиля грузим связи с предметами
                            .ThenInclude(ps => ps.Subject)   // 3. Внутри связи грузим сам предмет (название)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile!) // 4. Снова указываем на профиль
                        .ThenInclude(p => p.AvailabilitySlots) // 5. И грузим слоты времени напрямую из него
                    .FirstOrDefaultAsync(u => u.Id == currentUserId);

                if (currentUser?.Profile == null)
                {
                    _logger.Log($"[Search] У пользователя {currentUserId} нет профиля.");
                    return new List<MatchResult>();
                }

                // нахождение ВСЕХ остальных пользователей (кроме самого себя и заблокированных)
                var candidates = await _dbContext.Users
                    .Where(u => u.Id != currentUserId && !u.IsBlocked)
                    .Include(u => u.Profile)
                        .ThenInclude(p => p!.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject)
                    .Include(u => u.Profile)
                        .ThenInclude(p => p!.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile)
                        .ThenInclude(p => p!.AvailabilitySlots)
                    .ToListAsync();

                if (candidates.Count == 0)
                {
                    return new List<MatchResult>();
                }

                // Передача данных в чистый движок матчинга 
                // Движок считает баллы и возвращает отсортированный список
                var matches = await _matchingEngine.CalculateMatchesAsync(currentUser, candidates);

                _logger.Log($"[Search] Найдено {matches.Count} подходящих кандидатов для User {currentUserId}.");
                return matches;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Search] Ошибка при поиске кандидатов: {ex.Message}");
                throw; 
            }
        }

        // Поиск по фильтрам 
        public async Task<List<MatchResult>> SearchByFiltersAsync(int currentUserId, string query, int? subjectId, int? goalId)
        {
            try
            {
                var currentUser = await _dbContext.Users
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject!)
                                .ThenInclude(s => s.Category)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.AvailabilitySlots)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(u => u.Id == currentUserId);

                if (currentUser?.Profile == null)
                    return new List<MatchResult>();

                // Базовый запрос кандидатов
                var candidatesQuery = _dbContext.Users
                    .Where(u => u.Id != currentUserId && !u.IsBlocked && u.Profile != null)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject!)
                                .ThenInclude(s => s.Category)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.AvailabilitySlots)
                    .AsSplitQuery()
                    .AsQueryable();

                // Текстовый поиск: имя, вуз, email
                if (!string.IsNullOrWhiteSpace(query))
                {
                    var q = query.Trim().ToLowerInvariant();
                    candidatesQuery = candidatesQuery.Where(u =>
                        (u.Profile!.FullName.ToLower().Contains(q)) ||
                        (u.Profile.University.ToLower().Contains(q)) ||
                        (u.Email.ToLower().Contains(q)));
                }

                // Фильтр по предмету
                if (subjectId.HasValue)
                {
                    candidatesQuery = candidatesQuery.Where(u =>
                        u.Profile!.ProfileSubjects.Any(ps => ps.SubjectId == subjectId.Value));
                }

                // Фильтр по цели обучения
                if (goalId.HasValue)
                {
                    candidatesQuery = candidatesQuery.Where(u =>
                        u.Profile!.ProfileSubjects.Any(ps => ps.GoalId == goalId.Value));
                }

                var candidates = await candidatesQuery.ToListAsync();

                if (candidates.Count == 0)
                    return new List<MatchResult>();

                var matches = await _matchingEngine.CalculateMatchesAsync(currentUser, candidates);

                _logger.Log($"[Search] Найдено {matches.Count} подходящих кандидатов для User {currentUserId}.");
                return matches;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Search] Ошибка при поиске с фильтрами: {ex.Message}");
                throw;
            }
        }
    }
}