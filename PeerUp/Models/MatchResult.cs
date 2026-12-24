using System;
using System.Collections.Generic;
using System.Text;

namespace PeerUp.Models
{
    // результат матчинга
    public class MatchResult
    {
        // Объект пользователя-кандидата
        public User Candidate { get; set; }

        // Балл совместимости 
        public double Score { get; set; }

        // конструктор
        public MatchResult(User candidate, double score)
        {
            Candidate = candidate;
            Score = score;
        }
    }
}
