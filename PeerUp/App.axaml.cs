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
using PeerUp.Core;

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
        services.AddScoped<IAuthService, AuthServiceImpl>();
        services.AddScoped<IProfileService, ProfileServiceFromDb>();
        services.AddSingleton<IMatchingEngine, MatchingEngine>();
        services.AddScoped<ISearchService, SearchServiceFromDb>();
        services.AddHttpClient<IExternalApiClient, ExternalApiClient>(client =>
        {
            // таймаут если все зависнет
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IChatService, ChatService>();
        services.AddSingleton<ICallService, CallServiceStub>();
        services.AddSingleton<IRequestService, RequestServiceStub>();
        services.AddSingleton<FileLogger>();
        services.AddDbContext<AppDbContext>(options => 
            options.UseSqlServer("Server=localhost;Database=PeerUpDb;Trusted_Connection=True;TrustServerCertificate=True"));

        services.AddTransient<LoginViewModel>();
        services.AddTransient<RegisterViewModel>();
        services.AddTransient<ProfileViewModel>();
        services.AddTransient<SearchViewModel>();
        services.AddTransient<RequestsViewModel>();
        services.AddTransient<ChatViewModel>();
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