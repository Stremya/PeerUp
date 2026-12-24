using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PeerUp.Models;
using PeerUp.ViewModels;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace PeerUp.Views;

public partial class MainWindow : Window
{
    private const int SkipGuardMs = 300;
    private const int MinWelcomeMs = 1150;
    private const int MaxWaitForPageMs = 6000;
    private const int ClosingMs = 380;

    private bool _wasHeaderVisible;
    private bool _canSkipWelcome;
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
        if (!_canSkipWelcome)
            return;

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
            _canSkipWelcome = false;
            WelcomeOverlay.Classes.Remove("closing");
            WelcomeOverlay.Classes.Remove("play");
            WelcomeOverlay.Classes.Remove("animated");

            WelcomeOverlay.IsVisible = true;
            WelcomeOverlay.IsHitTestVisible = true;

            // Ждём рендер начального кадра, потом включаем Transitions, потом запускаем .play
            await WaitFrameAsync(token);
            WelcomeOverlay.Classes.Add("animated");

            await WaitFrameAsync(token);
            WelcomeOverlay.Classes.Add("play");

            await Task.Delay(SkipGuardMs, token);
            _canSkipWelcome = true;

            await Task.Delay(MinWelcomeMs - SkipGuardMs, token);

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

    private static async Task WaitFrameAsync(CancellationToken token)
    {
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
        token.ThrowIfCancellationRequested();
    }

    private bool IsStillOnAuthPage()
    {
        if (DataContext is not MainViewModel vm)
            return false;

        return vm.CurrentPage is null or LoginViewModel or RegisterViewModel;
    }

    private void HideWelcomeOverlay()
    {
        _canSkipWelcome = false;
        WelcomeOverlay.IsHitTestVisible = false;
        WelcomeOverlay.IsVisible = false;
        WelcomeOverlay.Classes.Remove("closing");
        WelcomeOverlay.Classes.Remove("play");
        WelcomeOverlay.Classes.Remove("animated");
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