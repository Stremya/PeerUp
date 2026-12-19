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
    private bool _hasConfirmPasswordError;
    private bool _isBusy;

    // Событие успешной регистрации для открытия мастера профиля
    public event Action<User>? RegistrationSucceeded;

    // Событие возврата на экран авторизации
    public event Action? NavigateToLoginRequested;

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
                HasConfirmPasswordError = false;
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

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

    public bool HasConfirmPasswordError
    {
        get => _hasConfirmPasswordError;
        set => SetProperty(ref _hasConfirmPasswordError, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    // Команда возврата на экран входа (NavigateToLoginCommand)
    [RelayCommand]
    private void NavigateToLogin()
    {
        NavigateToLoginRequested?.Invoke();
    }

    // Команда регистрации нового студента (RegisterCommand)
    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        HasEmailError = false;
        HasPasswordError = false;
        HasConfirmPasswordError = false;

        // Проверка формата email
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

        // Проверка подтверждения пароля
        if (string.IsNullOrWhiteSpace(ConfirmPassword) || Password != ConfirmPassword)
        {
            HasConfirmPasswordError = true;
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
                ErrorMessage = "Пользователь с таким email уже существует.";
                return;
            }

            RegistrationSucceeded?.Invoke(createdUser);
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось подключиться к базе данных. Проверьте соединение и повторите попытку.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
