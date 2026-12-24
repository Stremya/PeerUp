using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Media;
using PeerUp.Models;
using PeerUp.ViewModels;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace PeerUp.Views;

public partial class MainWindow : Window
{
    private const int MinWelcomeMs = 1150;
    private const int MaxWaitForPageMs = 6000;
    private const int ClosingMs = 360;

    private bool _wasHeaderVisible;
    private CancellationTokenSource? _welcomeCts;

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
        AppHeader.PropertyChanged += OnAppHeaderPropertyChanged;
    }

    private void OnWelcomeOverlayPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        CancelWelcome();
        HideWelcomeOverlay();
    }

    private void OnAppHeaderPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Visual.IsVisibleProperty)
            return;

        bool isNowVisible = e.GetNewValue<bool>();

        if (isNowVisible && !_wasHeaderVisible)
        {
            _ = PlayWelcomeAsync();
        }
        else if (!isNowVisible)
        {
            CancelWelcome();
            HideWelcomeOverlay();
        }

        _wasHeaderVisible = isNowVisible;
    }

    private async Task PlayWelcomeAsync()
    {
        CancelWelcome();
        var cts = new CancellationTokenSource();
        _welcomeCts = cts;
        var token = cts.Token;

        try
        {
            WelcomeOverlay.Classes.Remove("closing");
            WelcomeOverlay.Classes.Remove("play");
            ResetWelcomeVisualState();

            WelcomeOverlay.IsVisible = true;
            WelcomeOverlay.IsHitTestVisible = true;

            await Task.Delay(30, token);
            WelcomeOverlay.Classes.Add("play");

            await Task.Delay(MinWelcomeMs, token);

            int waited = 0;
            while (IsStillOnAuthPage() && waited < MaxWaitForPageMs)
            {
                await Task.Delay(40, token);
                waited += 40;
            }

            await Task.Delay(50, token);
            WelcomeOverlay.Classes.Add("closing");

            await Task.Delay(ClosingMs, token);
            HideWelcomeOverlay();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_welcomeCts, cts))
                _welcomeCts = null;
            cts.Dispose();
        }
    }

    private bool IsStillOnAuthPage()
    {
        if (DataContext is not MainViewModel vm)
            return false;

        return vm.CurrentPage is null or LoginViewModel or RegisterViewModel;
    }

    private void HideWelcomeOverlay()
    {
        WelcomeOverlay.IsHitTestVisible = false;
        WelcomeOverlay.IsVisible = false;
        WelcomeOverlay.Classes.Remove("closing");
        WelcomeOverlay.Classes.Remove("play");
        ResetWelcomeVisualState();
    }

    private void ResetWelcomeVisualState()
    {
        WelcomeOverlay.Opacity = 1;
        WelcomeOverlay.RenderTransform = new ScaleTransform(1, 1);

        WelcomeRing.Opacity = 0;
        WelcomeRing.RenderTransform = new ScaleTransform(0.85, 0.85);

        WelcomeCard.Opacity = 0;
        WelcomeCard.RenderTransform = new TransformGroup
        {
            Children =
            {
                new ScaleTransform(0.6, 0.6),
                new TranslateTransform(0, 18)
            }
        };

        WelcomeText.Opacity = 0;
        WelcomeText.RenderTransform = new TranslateTransform(0, 16);
    }

    private void CancelWelcome()
    {
        if (_welcomeCts is null)
            return;

        _welcomeCts.Cancel();
        _welcomeCts.Dispose();
        _welcomeCts = null;
    }
}