using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace PeerUp.Views;

public partial class RegisterView : UserControl
{
    private const string EyeOpenPath =
        "M12,5 C7,5 2.73,8.11 1,12.5 C2.73,16.89 7,20 12,20 C17,20 21.27,16.89 23,12.5 C21.27,8.11 17,5 12,5 Z M12,17.5 C9.24,17.5 7,15.26 7,12.5 C7,9.74 9.24,7.5 12,7.5 C14.76,7.5 17,9.74 17,12.5 C17,15.26 14.76,17.5 12,17.5 Z M12,9.5 C10.34,9.5 9,10.84 9,12.5 C9,14.16 10.34,15.5 12,15.5 C13.66,15.5 15,14.16 15,12.5 C15,10.84 13.66,9.5 12,9.5 Z";

    private const string EyeOffPath =
        "M2,4.27 L3.28,3 L21,20.72 L19.73,22 L16.65,18.92 C15.22,19.61 13.65,20 12,20 C7,20 2.73,16.89 1,12.5 C1.97,10.02 3.74,7.94 6,6.64 L2,4.27 Z M12,7.5 C14.76,7.5 17,9.74 17,12.5 C17,13.15 16.87,13.77 16.64,14.34 L19.56,17.26 C21.07,16.01 22.27,14.37 23,12.5 C21.27,8.11 17,5 12,5 C10.6,5 9.26,5.25 8.03,5.7 L10.2,7.87 C10.76,7.63 11.36,7.5 12,7.5 Z";

    public RegisterView()
    {
        InitializeComponent();
    }

    private void OnTogglePasswordClick(object? sender, RoutedEventArgs e)
    {
        PasswordBox.RevealPassword = !PasswordBox.RevealPassword;
        EyeIcon.Data = Geometry.Parse(PasswordBox.RevealPassword ? EyeOffPath : EyeOpenPath);
    }

    private void OnToggleConfirmPasswordClick(object? sender, RoutedEventArgs e)
    {
        ConfirmPasswordBox.RevealPassword = !ConfirmPasswordBox.RevealPassword;
        ConfirmEyeIcon.Data = Geometry.Parse(ConfirmPasswordBox.RevealPassword ? EyeOffPath : EyeOpenPath);
    }

    private void OnSendCodeClick(object? sender, RoutedEventArgs e)
    {
        CodeHintText.Text = "Запрос кода отправлен. Введите 6-значный код из письма.";
        CodeHintText.IsVisible = true;
    }
}
