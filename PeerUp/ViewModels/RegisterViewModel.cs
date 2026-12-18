using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class RegisterViewModel : ViewModelBase
{
    private readonly IAuthService _authService;

    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _hasEmailError;
    private bool _hasPasswordError;
    private bool _isBusy;

    // Событие успешной регистрации для открытия мастера профиля (UC-01, шаг 3)
    public event Action<User>? RegistrationSucceeded;

    public RegisterViewModel(IAuthService authService)
    {
        _authService = authService;
    }

    public string Email
    {
        get => _email;
        set
        {
            if (SetProperty(ref _email, value))
                HasEmailError = false;
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
                HasPasswordError = false;
        }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (SetProperty(ref _confirmPassword, value))
                HasPasswordError = false;
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    // Флаги для подсветки полей красной рамкой #EF4444 в UI (ERR-01)
    public bool HasEmailError
    {
        get => _hasEmailError;
        set => SetProperty(ref _hasEmailError, value);
    }

    public bool HasPasswordError
    {
        get => _hasPasswordError;
        set => SetProperty(ref _hasPasswordError, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    // Атрибут генерирует свойство RegisterCommand один раз без пересоздания
    [RelayCommand]
    private async Task RegisterAsync()
    {
        ErrorMessage = string.Empty;
        HasEmailError = false;
        HasPasswordError = false;

        // Проверка формата email (ERR-01)
        if (string.IsNullOrWhiteSpace(Email) || !Email.Contains('@') || !Email.Contains('.'))
        {
            HasEmailError = true;
            ErrorMessage = "Введите корректный email.";
            return;
        }

        // Проверка минимальной длины пароля < 6 символов (ERR-01)
        if (string.IsNullOrWhiteSpace(Password) || Password.Length < 6)
        {
            HasPasswordError = true;
            ErrorMessage = "Пароль должен содержать не менее 6 символов.";
            return;
        }

        // Проверка, что подтверждение заполнено и совпадает с паролем
        if (string.IsNullOrWhiteSpace(ConfirmPassword) || Password != ConfirmPassword)
        {
            HasPasswordError = true;
            ErrorMessage = "Пароли не совпадают.";
            return;
        }

        try
        {
            IsBusy = true;

            User? createdUser = await _authService.RegisterAsync(Email, Password);

            if (createdUser == null)
            {
                HasEmailError = true;
                ErrorMessage = "Пользователь с таким email уже существует";
                return;
            }

            RegistrationSucceeded?.Invoke(createdUser);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Ошибка при регистрации: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
