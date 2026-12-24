using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class RegisterViewModel : ViewModelBase
{
    private readonly IAuthService _authService;
    private readonly IEmailService? _emailService;
    private string? _expectedVerificationCode;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    private string _verificationCode = string.Empty;

    [ObservableProperty]
    private bool _isVerificationSent;

    [ObservableProperty]
    private bool _isEmailVerified;

    [ObservableProperty]
    private bool _isPasswordVisible;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasEmailError;

    [ObservableProperty]
    private bool _hasPasswordError;

    [ObservableProperty]
    private bool _hasConfirmPasswordError;

    [ObservableProperty]
    private bool _isBusy;

    public event Action<User>? RegistrationSucceeded;
    public event Action? NavigateToLoginRequested;

    public RegisterViewModel(IAuthService authService)
        : this(authService, null)
    {
    }

    public RegisterViewModel(IAuthService authService, IEmailService? emailService)
    {
        _authService = authService;
        _emailService = emailService;
    }

    partial void OnEmailChanged(string value)
    {
        HasEmailError = false;
        IsEmailVerified = false;
        IsVerificationSent = false;
        _expectedVerificationCode = null;
    }

    partial void OnPasswordChanged(string value) => HasPasswordError = false;

    partial void OnConfirmPasswordChanged(string value) => HasConfirmPasswordError = false;

    [RelayCommand]
    private void TogglePasswordVisibility() => IsPasswordVisible = !IsPasswordVisible;

    [RelayCommand]
    private void NavigateToLogin() => NavigateToLoginRequested?.Invoke();

    [RelayCommand]
    private async Task SendVerificationCodeAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        HasEmailError = false;

        if (!IsValidEmail(Email))
        {
            HasEmailError = true;
            ErrorMessage = "Введите корректный email.";
            return;
        }

        if (_emailService == null)
        {
            IsEmailVerified = true;
            StatusMessage = "Подтверждение кода пока не требуется.";
            return;
        }

        try
        {
            IsBusy = true;
            string code = Random.Shared.Next(100000, 999999).ToString();
            _expectedVerificationCode = code;
            await _emailService.SendVerificationCodeAsync(Email.Trim(), code);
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

        if (_emailService == null)
        {
            IsEmailVerified = true;
            StatusMessage = "Подтверждение кода пока не требуется.";
            return;
        }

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
    private async Task RegisterAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        HasEmailError = false;
        HasPasswordError = false;
        HasConfirmPasswordError = false;

        if (!IsValidEmail(Email))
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

        if (string.IsNullOrWhiteSpace(ConfirmPassword) || Password != ConfirmPassword)
        {
            HasConfirmPasswordError = true;
            ErrorMessage = "Пароли не совпадают.";
            return;
        }

        try
        {
            IsBusy = true;

            User? createdUser = await _authService.RegisterAsync(Email.Trim(), Password);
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

    private static bool IsValidEmail(string email) =>
        !string.IsNullOrWhiteSpace(email) && email.Contains('@') && email.Contains('.');
}
