using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // интерфейс поиска кандидата
    public interface ISearchService
    {
        // получение списка рекомендованных кандидатов для текущего пользователя
        Task<List<MatchResult>> GetRecommendedCandidatesAsync(int currentUserId);

        // Поиск по фильтрам
        Task<List<MatchResult>> SearchByFiltersAsync(int currentUserId, string query, int? subjectId, int? goalId);
    }
}
