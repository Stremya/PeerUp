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
using System.IO;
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
        var connectionString = File.Exists("connection.local.txt")
            ? File.ReadAllText("connection.local.txt").Trim()
            : "Server=.\\SQLEXPRESS;Database=PeerUpDb;Trusted_Connection=True;TrustServerCertificate=True";
        services.AddScoped<IAuthService, AuthServiceImpl>();
        services.AddScoped<IProfileService, ProfileServiceFromDb>();
        services.AddSingleton<IMatchingEngine, MatchingEngine>();
        services.AddScoped<ISearchService, SearchServiceFromDb>();
        services.AddScoped<IModerationService, ModerationServiceFromDb>();
        services.AddScoped<IAdminService, AdminServiceFromDb>();
        services.AddHttpClient<IExternalApiClient, ExternalApiClient>(client =>
        {
            // таймаут если все зависнет
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IChatService, ChatService>();
        services.AddSingleton<ICallService>(sp =>
        {
            int port = 5050;
            var args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && int.TryParse(args[1], out var p)) port = p;
            return new CallService(sp.GetRequiredService<FileLogger>(), listenPort: port);
        });
        services.AddScoped<IRequestService, RequestServiceFromDb>();
        services.AddSingleton<IEmailService, EmailService>();
        services.AddScoped<IModerationService, ModerationServiceFromDb>();
        services.AddScoped<IAdminService, AdminServiceFromDb>();
        services.AddScoped<ITaskService, TaskServiceFromDb>();
        services.AddSingleton<FileLogger>();
        services.AddSingleton<BackgroundSyncWorker>();
        services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlServer(connectionString));
        services.AddScoped<AppDbContext>(sp =>
            sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());



        services.AddTransient<LoginViewModel>();
        services.AddTransient<RegisterViewModel>();
        services.AddTransient<ProfileViewModel>();
        services.AddTransient<SearchViewModel>();
        services.AddTransient<RequestsViewModel>();
        services.AddTransient<ChatViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<ModeratorViewModel>();
        services.AddTransient<AdminViewModel>();

        Provider = services.BuildServiceProvider();

        try
        {
            using var scope = Provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.Migrate();   // сам применит все миграции, включая новые SQL-объекты
            DbSeeder.Seed(db);
        }
        catch (Exception ex)
        {
            Provider.GetRequiredService<FileLogger>().Log($"[Startup] Ошибка инициализации БД: {ex.Message}");
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Provider.GetRequiredService<MainViewModel>(),
            };
            desktop.Exit += (_, _) => (Provider as IDisposable)?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}