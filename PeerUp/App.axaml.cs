using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Core;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Services;
using PeerUp.Services.Network;
using PeerUp.ViewModels;
using PeerUp.Views;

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
        var localFile = Path.Combine(AppContext.BaseDirectory, "connection.local.txt");
        var connectionString = File.Exists(localFile)
            ? File.ReadAllText(localFile).Trim()
            : "Server=localhost;Database=PeerUpDb;Trusted_Connection=True;TrustServerCertificate=True";

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseSqlServer(connectionString));
        services.AddScoped<AppDbContext>(sp =>
            sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

        services.AddSingleton<FileLogger>();
        services.AddSingleton<IMatchingEngine, MatchingEngine>();
        services.AddSingleton<BackgroundSyncWorker>();
        services.AddSingleton<IFileStorageService, FileStorageServiceFromDisk>();

        services.AddSingleton<ICallService>(sp =>
        {
            int port = 5050;
            var args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && int.TryParse(args[1], out var p)) port = p;
            return new CallService(sp.GetRequiredService<FileLogger>(), listenPort: port);
        });

        services.AddScoped<IAuthService, AuthServiceImpl>();
        services.AddScoped<IProfileService, ProfileServiceFromDb>();
        services.AddScoped<ISearchService, SearchServiceFromDb>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<IRequestService, RequestServiceFromDb>();
        services.AddScoped<IModerationService, ModerationServiceFromDb>();
        services.AddScoped<IAdminService, AdminServiceFromDb>();
        services.AddScoped<ITaskService, TaskServiceFromDb>();

        services.AddHttpClient<IExternalApiClient, ExternalApiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        IEmailService? TryCreateEmailService(IServiceProvider sp)
        {
            var logger = sp.GetRequiredService<FileLogger>();
            try
            {
                return new EmailService(logger);
            }
            catch (Exception ex)
            {
                logger.Log($"[Startup] EmailService отключён: {ex.Message}");
                return null;
            }
        }

        services.AddTransient<LoginViewModel>(sp =>
            new LoginViewModel(sp.GetRequiredService<IAuthService>(), TryCreateEmailService(sp)));
        services.AddTransient<RegisterViewModel>(sp =>
            new RegisterViewModel(sp.GetRequiredService<IAuthService>(), TryCreateEmailService(sp)));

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
            db.Database.Migrate();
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
