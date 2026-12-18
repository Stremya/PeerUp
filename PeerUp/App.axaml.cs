using Avalonia;
using System;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.ViewModels;
using PeerUp.Views;
using PeerUp.Interfaces;
using PeerUp.Services.Stubs;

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
        services.AddSingleton<IAuthService, AuthServiceStub>();
        services.AddSingleton<IProfileService, ProfileServiceStub>();
        Provider = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}