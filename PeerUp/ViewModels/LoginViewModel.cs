using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;
using PeerUp.Services;

namespace PeerUp.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _authService;
    private readonly IEmailService? _emailService;
    private string? _expectedVerificationCode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Login))]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _verificationCode = string.Empty;

    [ObservableProperty]
    private bool _isVerificationSent;

    [ObservableProperty]
    private bool _isEmailVerified;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasEmailError;

    [ObservableProperty]
    private bool _hasPasswordError;

    [ObservableProperty]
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

    public string Login
    {
        get => Email;
        set => Email = value;
    }

    partial void OnEmailChanged(string value)
    {
        HasEmailError = false;
        IsEmailVerified = false;
        IsVerificationSent = false;
        _expectedVerificationCode = null;
    }

    partial void OnPasswordChanged(string value) => HasPasswordError = false;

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
                ErrorMessage = "Неверный логин, email или пароль.";
                return;
            }

            LoginSucceeded?.Invoke(user);
        }
        catch (UserBlockedException ex)
        {
            ErrorMessage = ex.Message;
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
