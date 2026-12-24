using PeerUp.Models;
using PeerUp.Services;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace PeerUp.Data
{
    public static class DbSeeder
    {
        private static (string Hash, string Salt) CreatePasswordHash(string password)
        {
            byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            byte[] combined = new byte[saltBytes.Length + passwordBytes.Length];

            Buffer.BlockCopy(saltBytes, 0, combined, 0, saltBytes.Length);
            Buffer.BlockCopy(passwordBytes, 0, combined, saltBytes.Length, passwordBytes.Length);

            byte[] hashBytes = SHA256.HashData(combined);

            return (Convert.ToBase64String(hashBytes), Convert.ToBase64String(saltBytes));
        }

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

            if (!db.Users.Any(u => u.Username == "admin"))
            {
                var (hash, salt) = CreatePasswordHash("admin123");
                db.Users.Add(new User
                {
                    Username = "admin",
                    Email = "admin@peerup.edu.ru",
                    PasswordHash = hash,
                    Salt = salt,
                    CreatedAt = DateTime.UtcNow,
                    IsBlocked = false,
                    Role = UserRole.Admin,
                    Profile = new Profile
                    {
                        FullName = "Администратор PeerUP",
                        University = "ЗабГУ",
                        TimeZoneOffset = 9
                    }
                });
            }

            if (!db.Users.Any(u => u.Username == "moder"))
            {
                var (hash, salt) = CreatePasswordHash("moder123");
                db.Users.Add(new User
                {
                    Username = "moder",
                    Email = "moder@peerup.edu.ru",
                    PasswordHash = hash,
                    Salt = salt,
                    CreatedAt = DateTime.UtcNow,
                    IsBlocked = false,
                    Role = UserRole.Moder,
                    Profile = new Profile
                    {
                        FullName = "Модератор PeerUP",
                        University = "ЗабГУ",
                        TimeZoneOffset = 9
                    }
                });
            }

            db.SaveChanges();
        }
    }
}