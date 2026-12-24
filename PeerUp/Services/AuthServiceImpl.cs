using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Models;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Services
{
    public sealed class UserBlockedException : Exception
    {
        public UserBlockedException(string message = "Аккаунт заблокирован.")
            : base(message)
        {
        }
    }

    // реализация авторизации через бд
    public class AuthServiceImpl : IAuthService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        // конструктор
        public AuthServiceImpl(AppDbContext dbContext, FileLogger logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        // Регистрация
        public async Task<User?> RegisterAsync(string email, string password)
        {
            try
            {
                string normalizedEmail = email.Trim().ToLower();

                // проверка не занят ли email
                bool exists = await _dbContext.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail);
                if (exists)
                {
                    _logger.Log($"[Auth] Попытка регистрации существующего email: {email}");
                    return null;
                }

                // генерация соли для хеширования
                byte[] salt = GenerateSalt();

                // хеширование пароля
                byte[] hashBytes = HashPassword(password, salt);

                // создания объекта пользователя
                var newUser = new User
                {
                    Email = normalizedEmail,
                    Username = await GenerateUsernameAsync(normalizedEmail),
                    PasswordHash = Convert.ToBase64String(hashBytes),
                    Salt = Convert.ToBase64String(salt),
                    CreatedAt = DateTime.Now,
                    Role = UserRole.Student,
                    IsBlocked = false
                };

                // сохранение в бд
                await _dbContext.Users.AddAsync(newUser);
                await _dbContext.SaveChangesAsync();

                _logger.Log($"[Auth] Пользователь успешно зарегистрирован: {email}");
                return newUser;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Auth] Ошибка при регистрации ({email}): {ex}");
                throw;
            }
        }

        // вход
        public async Task<User?> LoginAsync(string identifier, string password)
        {
            try
            {
                string normalized = identifier.Trim().ToLower();

                var user = await _dbContext.Users.FirstOrDefaultAsync(u =>
                    u.Email.ToLower() == normalized ||
                    (u.Username != null && u.Username.ToLower() == normalized));

                if (user == null)
                {
                    _logger.Log($"[Auth] Неудачный вход: пользователь не найден ({identifier})");
                    return null;
                }

                // получение соли из базы данных
                byte[] storedSalt = Convert.FromBase64String(user.Salt ?? "");
                byte[] storedHashBytes = Convert.FromBase64String(user.PasswordHash);

                // Хеширование введенного пароля той же солью
                byte[] inputHashBytes = HashPassword(password, storedSalt);

                // сравнение хэшов побайтно
                if (!storedHashBytes.SequenceEqual(inputHashBytes))
                {
                    _logger.Log($"[Auth] Неудачный вход: неверный пароль ({identifier})");
                    return null;
                }

                if (user.IsBlocked)
                {
                    _logger.Log($"[Auth] Отказ во входе: аккаунт заблокирован ({identifier}, Id={user.Id})");
                    throw new UserBlockedException("Ваш аккаунт заблокирован. Обратитесь к администратору.");
                }

                _logger.Log($"[Auth] Успешный вход: {identifier}");
                return user;
            }
            catch (UserBlockedException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Log($"[Auth] Ошибка при входе ({identifier}): {ex.Message}");
                throw;
            }
        }

        // генерация соли
        private static byte[] GenerateSalt()
        {
            using var rng = RandomNumberGenerator.Create();
            byte[] salt = new byte[16];
            rng.GetBytes(salt);
            return salt;
        }

        // хеширование пароля с солью
        private static byte[] HashPassword(string password, byte[] salt)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            byte[] combined = new byte[salt.Length + passwordBytes.Length];

            Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
            Buffer.BlockCopy(passwordBytes, 0, combined, salt.Length, passwordBytes.Length);

            using var sha256 = SHA256.Create();
            return sha256.ComputeHash(combined);
        }

        private async Task<string> GenerateUsernameAsync(string email)
        {
            var prefix = email.Contains('@') ? email.Split('@')[0] : email;
            prefix = new string(prefix.Where(char.IsLetterOrDigit).ToArray());
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "user";

            var candidate = prefix;
            var suffix = 1;
            while (await _dbContext.Users.AnyAsync(u => u.Username == candidate))
                candidate = $"{prefix}_{suffix++}";

            return candidate;
        }
    }
}