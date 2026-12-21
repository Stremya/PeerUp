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

    // Событие успешного входа для переключения экрана на личный кабинет
    public event Action<User>? LoginSucceeded;

    // Событие перехода на экран регистрации
    public event Action? NavigateToRegisterRequested;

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
            {
                OnPropertyChanged(nameof(Login));
                HasEmailError = false;
            }
        }
    }

    // Алиас для биндинга поля Email/Login в обновлённом View
    public string Login
    {
        get => _email;
        set => Email = value;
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

    // Команда перехода на форму регистрации (NavigateToRegisterCommand)
    [RelayCommand]
    private void NavigateToRegister()
    {
        NavigateToRegisterRequested?.Invoke();
    }

    // Команда авторизации пользователя (LoginCommand)
    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        HasEmailError = false;
        HasPasswordError = false;

        string identifier = Email.Trim();
        if (string.IsNullOrWhiteSpace(identifier))
        {
            HasEmailError = true;
            ErrorMessage = "Введите email или логин.";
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

            User? user = await _authService.LoginAsync(identifier, Password);

            if (user == null)
            {
                HasEmailError = true;
                HasPasswordError = true;
                ErrorMessage = "Неверный логин или пароль.";
                return;
            }

            LoginSucceeded?.Invoke(user);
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