using System;

namespace PeerUp.Models
{
    // Пользовательские роли
    public enum UserRole : byte
    {
        Student = 0,
        Moder = 1,
        Admin = 2
    }

    // модель зарегестрированного пользователя
    public class User
    {
        public int Id { get; set; } // id пользователя
        public string Username { get; set; } = string.Empty; // логин пользователя
        public string Email { get; set; } = string.Empty; // email пользователя
        public string PasswordHash { get; set; } = string.Empty; // пароль от аккаунта пользователя
        public string? Salt { get; set; } // соль пароля
        public DateTime CreatedAt { get; set; } // когда создан аккаунт
        public bool IsBlocked { get; set; } // заблокирован ли пользователь
        public UserRole Role { get; set; } // роль 
        public Profile? Profile { get; set; } // профиль пользователя
    }
}
