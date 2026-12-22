using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class RegisterViewModel : ViewModelBase
{
    private readonly IAuthService _authService;
    private readonly IEmailService? _emailService;

    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _verificationCode = string.Empty;
    private string? _expectedVerificationCode;
    private bool _isVerificationSent;
    private bool _isEmailVerified;
    private bool _isPasswordVisible;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _hasEmailError;
    private bool _hasPasswordError;
    private bool _hasConfirmPasswordError;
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

    public string Email
    {
        get => _email;
        set
        {
            if (SetProperty(ref _email, value))
            {
                HasEmailError = false;
                IsEmailVerified = false;
                IsVerificationSent = false;
                _expectedVerificationCode = null;
            }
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

    public bool IsPasswordVisible
    {
        get => _isPasswordVisible;
        set => SetProperty(ref _isPasswordVisible, value);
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

    /*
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
    */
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
        
        /*
        if (_emailService != null && !IsEmailVerified)
        {
            ErrorMessage = "Подтвердите email кодом из письма.";
            return;
        }
        */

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