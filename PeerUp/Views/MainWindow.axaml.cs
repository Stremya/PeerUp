using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using PeerUp.Models;

namespace PeerUp.Views;

public partial class MainWindow : Window
{
    public static readonly FuncValueConverter<UserRole, IBrush> RoleAvatarBrushConverter =
        new(role => role switch
        {
            UserRole.Admin => new SolidColorBrush(Color.Parse("#EF4444")),
            UserRole.Moder => new SolidColorBrush(Color.Parse("#F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#6366F1"))
        });

    public static readonly FuncValueConverter<UserRole, IBrush> RoleBadgeBgConverter =
        new(role => role switch
        {
            UserRole.Admin => new SolidColorBrush(Color.Parse("#26EF4444")),
            UserRole.Moder => new SolidColorBrush(Color.Parse("#26F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#246366F1"))
        });

    public static readonly FuncValueConverter<UserRole, IBrush> RoleBadgeBorderConverter =
        new(role => role switch
        {
            UserRole.Admin => new SolidColorBrush(Color.Parse("#66EF4444")),
            UserRole.Moder => new SolidColorBrush(Color.Parse("#66F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#556366F1"))
        });

    public static readonly FuncValueConverter<UserRole, IBrush> RoleBadgeTextConverter =
        new(role => role switch
        {
            UserRole.Admin => new SolidColorBrush(Color.Parse("#F87171")),
            UserRole.Moder => new SolidColorBrush(Color.Parse("#F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#818CF8"))
        });

    public static readonly FuncValueConverter<UserRole, bool> IsOnlyModeratorConverter =
    new(role => role == UserRole.Moder);

    public MainWindow()
    {
        InitializeComponent();
    }
}