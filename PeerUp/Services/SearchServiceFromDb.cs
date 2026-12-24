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
                    .AsNoTracking()
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.AvailabilitySlots)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(u => u.Id == currentUserId);

                if (currentUser?.Profile == null)
                {
                    _logger.Log($"[Search] У пользователя {currentUserId} нет профиля.");
                    return new List<MatchResult>();
                }

                var candidates = await _dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.Id != currentUserId && !u.IsBlocked)
                    .Include(u => u.Profile)
                        .ThenInclude(p => p!.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject)
                    .Include(u => u.Profile)
                        .ThenInclude(p => p!.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile)
                        .ThenInclude(p => p!.AvailabilitySlots)
                    .AsSplitQuery()
                    .ToListAsync();

                if (candidates.Count == 0)
                    return new List<MatchResult>();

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
                    .AsNoTracking()
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject!)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.AvailabilitySlots)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(u => u.Id == currentUserId);

                if (currentUser?.Profile == null)
                    return new List<MatchResult>();

                var candidatesQuery = _dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.Id != currentUserId && !u.IsBlocked && u.Profile != null)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.Subject!)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.ProfileSubjects)
                            .ThenInclude(ps => ps.StudyGoal)
                    .Include(u => u.Profile!)
                        .ThenInclude(p => p.AvailabilitySlots)
                    .AsSplitQuery()
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(query))
                {
                    var q = query.Trim().ToLowerInvariant();
                    candidatesQuery = candidatesQuery.Where(u =>
                        (u.Profile!.FullName.ToLower().Contains(q)) ||
                        (u.Profile.University.ToLower().Contains(q)) ||
                        (u.Email.ToLower().Contains(q)));
                }

                if (subjectId.HasValue)
                {
                    candidatesQuery = candidatesQuery.Where(u =>
                        u.Profile!.ProfileSubjects.Any(ps => ps.SubjectId == subjectId.Value));
                }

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