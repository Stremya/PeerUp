using PeerUp.Models;
using PeerUp.Interfaces;
using System.Threading.Tasks;

namespace PeerUp.Services.Stubs
{
    // заглушка реализации интерфейса аутентификации
    public class AuthServiceStub : IAuthService
    {
        // заглушка реализации регистрации
        public Task<User?> RegisterAsync(string email, string password)
            => Task.FromResult<User?>(new User { Email = email });

        // заглушка реализации входа
        public Task<User?> LoginAsync(string email, string password)
            => Task.FromResult<User?>(new User { Email = email });
    }
}