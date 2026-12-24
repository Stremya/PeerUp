using System;
using System.Threading.Tasks;
using PeerUp.Models;

namespace PeerUp.Interfaces
{
    // контракт авторизации
    public interface IAuthService
    {
        // регистрация
        Task<User?> RegisterAsync(string email, string password);
        // вход
        Task<User?> LoginAsync(string email, string password);
    }
}