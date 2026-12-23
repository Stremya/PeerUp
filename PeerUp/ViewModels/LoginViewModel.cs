using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _authService;
    private readonly IEmailService? _emailService;

    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _verificationCode = string.Empty;
    private string? _expectedVerificationCode;
    private bool _isVerificationSent;
    private bool _isEmailVerified;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _hasEmailError;
    private bool _hasPasswordError;
    private bool _isBusy;

    public event Action<User>? LoginSucceeded;
    public event Action? NavigateToRegisterRequested;

    public LoginViewModel(IAuthService authService)
        : this(authService, null)
    {
    }

    public LoginViewModel(IAuthService authService, IEmailService? emailService)
    {
        _authService = authService;
        _emailService = emailService;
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
                IsEmailVerified = false;
                IsVerificationSent = false;
                _expectedVerificationCode = null;
            }
        }
    }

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

    public string VerificationCode
    {
        get => _verificationCode;
        set => SetProperty(ref _verificationCode, value);
    }

    public bool IsVerificationSent
    {
        get => _isVerificationSent;
        private set => SetProperty(ref _isVerificationSent, value);
    }

    public bool IsEmailVerified
    {
        get => _isEmailVerified;
        private set => SetProperty(ref _isEmailVerified, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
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

    [RelayCommand]
    private void NavigateToRegister() => NavigateToRegisterRequested?.Invoke();

    [RelayCommand]
    private async Task SendVerificationCodeAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        HasEmailError = false;

        string email = Email.Trim();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || !email.Contains('.'))
        {
            HasEmailError = true;
            ErrorMessage = "Введите корректный email для отправки кода.";
            return;
        }

        if (_emailService == null)
        {
            IsEmailVerified = true;
            StatusMessage = "Подтверждение кода не требуется.";
            return;
        }

        try
        {
            IsBusy = true;
            string code = Random.Shared.Next(100000, 999999).ToString();
            _expectedVerificationCode = code;
            await _emailService.SendVerificationCodeAsync(email, code);
            IsVerificationSent = true;
            StatusMessage = "Код подтверждения отправлен на почту.";
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось отправить код подтверждения.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void VerifyCode()
    {
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(_expectedVerificationCode))
        {
            IsEmailVerified = false;
            ErrorMessage = "Сначала отправьте код подтверждения на email.";
            return;
        }

        if (string.Equals(VerificationCode.Trim(), _expectedVerificationCode, StringComparison.Ordinal))
        {
            IsEmailVerified = true;
            StatusMessage = "Email подтверждён.";
        }
        else
        {
            IsEmailVerified = false;
            ErrorMessage = "Неверный код подтверждения.";
        }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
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

        if (IsVerificationSent && !IsEmailVerified && !string.IsNullOrWhiteSpace(VerificationCode))
        {
            VerifyCode();
            if (!IsEmailVerified) return;
        }

        try
        {
            IsBusy = true;

            User? user = await _authService.LoginAsync(identifier, Password);
            if (user == null)
            {
                HasEmailError = true;
                HasPasswordError = true;
                ErrorMessage = "Неверный email или пароль.";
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
