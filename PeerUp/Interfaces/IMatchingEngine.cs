using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PeerUp.Models;

namespace PeerUp.Interfaces
{
    // интерфейс матчинга
    public interface IMatchingEngine
    {
        // главный метод поиска 
        Task<List<MatchResult>> CalculateMatchesAsync(
            User currentUser,
            List<User> candidate,
            CancellationToken token = default);

        // метод считающий проценты двух людей
        double CalculateCompatibilityScore(Profile profileA, Profile profileB);
    }
}
