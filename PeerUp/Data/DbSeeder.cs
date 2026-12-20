using System.Linq;
using PeerUp.Models;

namespace PeerUp.Data
{
    public static class DbSeeder
    {
        public static void Seed(AppDbContext db)
        {
            if (!db.Subjects.Any())
            {
                db.Subjects.AddRange(
                    new Subject { Name = "C#", Category = "IT" },
                    new Subject { Name = "C++", Category = "IT" },
                    new Subject { Name = "Базы данных и SQL", Category = "IT" },
                    new Subject { Name = "Алгоритмы и структуры данных", Category = "IT" },
                    new Subject { Name = "Python", Category = "IT" },
                    new Subject { Name = "Математика", Category = "Науки" },
                    new Subject { Name = "Физика", Category = "Науки" },
                    new Subject { Name = "Английский язык", Category = "Языки" },
                    new Subject { Name = "Русский язык", Category = "Языки" });
            }

            if (!db.StudyGoals.Any())
            {
                db.StudyGoals.AddRange(
                    new StudyGoal { Title = "Подготовка к экзамену" },
                    new StudyGoal { Title = "Менторство" },
                    new StudyGoal { Title = "Обучение" },
                    new StudyGoal { Title = "Совместный проект / курсач" },
                    new StudyGoal { Title = "Разбор лабораторных" },
                    new StudyGoal { Title = "Подтянуть оценки" });
            }

            db.SaveChanges();
        }
    }
}