using PeerUp.Interfaces;
using PeerUp.Models;
using PeerUp.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PeerUp.Core
{
    // движок матчинга
    public class MatchingEngine : IMatchingEngine
    {
        
        // метод для сервиса поиска
        public async Task<List<MatchResult>> CalculateMatchesAsync(
            User currentUser,
            List<User> candidates,
            CancellationToken token = default)
        {
            // результаты матчинга
            var results = new List<MatchResult>();

            if (currentUser?.Profile == null) return results;

            // перебор кандидатов
            foreach (var cand in candidates) 
            { 
                if (token.IsCancellationRequested) break;
                if (cand.Id == currentUser.Id || cand.Profile == null) continue;

                double score = CalculateCompatibilityScore(currentUser.Profile, cand.Profile);

                if (score > 0.20)
                {
                    results.Add(new MatchResult(cand, score));
                }
            }
            await Task.Delay(10, token);
            return results.OrderByDescending(r => r.Score).ToList();
        }

        // формулы для расчета
        public double CalculateCompatibilityScore(Profile profileA, Profile profileB)
        {
            if (profileA == null || profileB == null) return 0;
          
            double sSubj = 0; // критерий предметов
            double sGoal = 0; // критерий целей
            double sLevel = 0; // критерий уровня
            double sTime = 0; // критерий свободного времени

            // --- расчет критерия предметов ---
            var subjectsAIds = profileA.ProfileSubjects.Select(ps => ps.SubjectId).Distinct().ToHashSet();
            var subjectsBIds = profileB.ProfileSubjects.Select(ps => ps.SubjectId).Distinct().ToHashSet();

            // объединение: сколько предметов совпадает
            int commonCount = subjectsAIds.Intersect(subjectsBIds).Count();

            if (commonCount > 0)
            {
                int denominator = Math.Max(subjectsAIds.Count, subjectsBIds.Count);

                // Дополнительный бонус за полное покрытие меньшего профиля
                // Если у Б 1 предмет, и он есть у А, то для Б это 100% релевантности.
                // Можно добавить коэффициент, но для начала используем базовую нормировку.

                sSubj = ((double)commonCount / denominator) * 40.0;
            }

            // --- расчет критерия целей ---
            if (commonCount > 0)
            {
                double sumGoalScores = 0;

                // интеграция по общим предметам
                foreach (var subjectId in subjectsAIds.Intersect(subjectsBIds))
                {
                    // берется первая попавшая цель для предмета 
                    var goalA = profileA.ProfileSubjects.FirstOrDefault(ps => ps.SubjectId == subjectId);
                    var goalB = profileB.ProfileSubjects.FirstOrDefault(ps => ps.SubjectId == subjectId);

                    if (goalA?.StudyGoal != null && goalB?.StudyGoal != null)
                    {
                        string goalTitleA = goalA.StudyGoal.Title.ToLowerInvariant();
                        string goalTitleB = goalB.StudyGoal.Title.ToLowerInvariant();

                        // ЛОГИКА ПАРНЫХ ЦЕЛЕЙ (MENTOR <-> LEARNER)
                        bool isMentorLearnerPair =
                            (goalTitleA.Contains("ментор") && goalTitleB.Contains("обучен")) ||
                            (goalTitleA.Contains("обучен") && goalTitleB.Contains("ментор"));

                        bool isPeerPair =
                            (goalTitleA.Contains("проект") && goalTitleB.Contains("проект")) ||
                            (goalTitleA.Contains("курсач") && goalTitleB.Contains("курсач"));

                        if (isMentorLearnerPair)
                        {
                            // Идеальная связка: один учит, другой учится
                            sumGoalScores += 1.0;
                        }
                        else if (goalTitleA == goalTitleB)
                        {
                            // Полное совпадение (например, оба хотят проект)
                            sumGoalScores += 0.8;
                        }
                        else if (isPeerPair)
                        {
                            // Похожие активности
                            sumGoalScores += 0.6;
                        }
                        else
                        {
                            // Несовместимые цели (например, экзамен и менторство)
                            sumGoalScores += 0.2;
                        }
                    }
                }

                // усреднение по количеству общих предметов
                sGoal = (sumGoalScores / commonCount) * 25.0;
            }

            // --- расчет критерия уровня ---
            if (commonCount > 0)
            {
                double sumLevelScores = 0;

                foreach (var subjectId in subjectsAIds.Intersect(subjectsBIds))
                {
                    var levelA = profileA.ProfileSubjects.FirstOrDefault(ps => ps.SubjectId == subjectId)?.Level ?? 1;
                    var levelB = profileB.ProfileSubjects.FirstOrDefault(ps => ps.SubjectId == subjectId)?.Level ?? 1;

                    // Вычисление разницы модульно
                    int deltaL = Math.Abs(levelA - levelB);


                    double levelScore = 1.0 - (Math.Min(deltaL, 4) / 4.0);

                    sumLevelScores += levelScore;
                }
                sLevel = (sumLevelScores / commonCount) * 10.0;
            }

            // --- расчет критерия свободного времени ---
            // подготовка слотов пользователя A в utc
            var slotsAUtc = PrepareSlotsUtc(profileA.AvailabilitySlots, profileA.TimeZoneOffset);
            // подготовка слотов пользователя B в utc
            var slotsBUtc = PrepareSlotsUtc(profileB.AvailabilitySlots, profileB.TimeZoneOffset);

            // расчет общего количества часов доступности у A для знаменателя
            double hoursA = slotsAUtc.Sum(s => s.EndHour - s.StartHour);
            double hoursB = slotsBUtc.Sum(s => s.EndHour - s.StartHour);
            double maxHours = Math.Max(hoursA, hoursB);

            if (maxHours > 0)
            {
                // расчет часов пересечения
                double overlapHours = CalculateOverlapHours(slotsAUtc, slotsBUtc);

                double ratio = Math.Min(1.0, overlapHours / maxHours);
                sTime = ratio * 25.0;
            }
            
            // Итоговый процент
            double totalScoreRaw = sSubj + sGoal + sLevel + sTime;

            return totalScoreRaw / 100.0;
        }

        // перевод слотов в UTC
        private List<AvailabilitySlot> PrepareSlotsUtc(List<AvailabilitySlot> slots, int timeZoneOffset)
        {
            if (slots == null) return new List<AvailabilitySlot>();

            var utcSlots = new List<AvailabilitySlot>();

            foreach (var slot in slots)
            {
                // создание копии чтобы не менять оригинал
                var utcSlot = new AvailabilitySlot
                {
                    DayOfWeek = slot.DayOfWeek,
                    StartHour = slot.StartHour,
                    EndHour = slot.EndHour,
                    ProfileId = slot.ProfileId
                };

                // корректировка времени на offset
                int newStart = utcSlot.StartHour - timeZoneOffset;
                int newEnd = utcSlot.EndHour - timeZoneOffset;

                // обработка перехода через полночь
                while (newStart < 0) { newStart += 24; utcSlot.DayOfWeek = DecrementDay(utcSlot.DayOfWeek); }
                while (newStart >= 24) { newStart -= 24; utcSlot.DayOfWeek = IncrementDay(utcSlot.DayOfWeek);  }

                while (newEnd <= 0) { newEnd += 24; }
                while (newEnd > 24) { newEnd -= 24; }

                
                utcSlot.StartHour = (byte)newStart;
                utcSlot.EndHour = (byte)newEnd;
                utcSlots.Add(utcSlot);
                
            }
            return utcSlots;
        }

        private byte IncrementDay(byte day) => (byte)((day % 7) + 1);
        private byte DecrementDay(byte day) => (byte)(((day - 2 + 7) % 7) + 1);

        // расчет часов пересечения
        private double CalculateOverlapHours(List<AvailabilitySlot> slotsA, List<AvailabilitySlot> slotsB)
        {
            double totalOverlap = 0;

            foreach (var slotA in slotsA)
            {
                foreach (var slotB in slotsB)
                {
                    if (slotA.DayOfWeek != slotB.DayOfWeek) continue;

                    int startMax = Math.Max(slotA.StartHour, slotB.StartHour);
                    int endMin = Math.Min(slotA.EndHour, slotB.EndHour);

                    if (endMin > startMax)
                    {
                        totalOverlap += (endMin - startMax);
                    }
                }
            }

            return totalOverlap;
        }
    }
}
