using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _authService;

    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _hasEmailError;
    private bool _hasPasswordError;
    private bool _isBusy;

    // Событие успешного входа для переключения экрана на личный кабинет (F-02)
    public event Action<User>? LoginSucceeded;

    public LoginViewModel(IAuthService authService)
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

    // Атрибут генерирует свойство LoginCommand один раз без пересоздания
    [RelayCommand]
    private async Task LoginAsync()
    {
        ErrorMessage = string.Empty;
        HasEmailError = false;
        HasPasswordError = false;

        // Валидация согласно ERR-01
        if (string.IsNullOrWhiteSpace(Email) || !Email.Contains('@') || !Email.Contains('.'))
        {
            HasEmailError = true;
            ErrorMessage = "Введите корректный email.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Password) || Password.Length < 6)
        {
            HasPasswordError = true;
            ErrorMessage = "Пароль должен содержать не менее 6 символов.";
            return;
        }

        try
        {
            IsBusy = true;

            User? user = await _authService.LoginAsync(Email, Password);

            if (user == null)
            {
                HasEmailError = true;
                HasPasswordError = true;
                ErrorMessage = "Неверный логин или пароль";
                return;
            }

            LoginSucceeded?.Invoke(user);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Ошибка при входе: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
