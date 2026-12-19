using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Services.Stubs;
using PeerUp.ViewModels;
using PeerUp.Views;
using PeerUp.Services.Network;
using System;
using PeerUp.Services;

namespace PeerUp;

public partial class App : Application
{
    public static IServiceProvider? Provider { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();

        // Ваши текущие сервисы без изменений
        services.AddSingleton<IAuthService, AuthServiceStub>();
        services.AddSingleton<IProfileService, ProfileServiceStub>();
        services.AddSingleton<IExternalApiClient, ExternalApiClient>();
        services.AddSingleton<IChatService, ChatServiceStub>();
        services.AddSingleton<FileLogger>();

        // Только то, что нужно для работы MainViewModel(IServiceProvider)
        services.AddTransient<LoginViewModel>();
        services.AddTransient<RegisterViewModel>();
        services.AddTransient<ProfileViewModel>();
        services.AddSingleton<MainViewModel>();

        Provider = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Provider.GetRequiredService<MainViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
