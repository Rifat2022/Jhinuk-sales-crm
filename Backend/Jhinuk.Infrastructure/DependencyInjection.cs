using Jhinuk.Application.Admin;
using Jhinuk.Application.Auth;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Crm.Import;
using Jhinuk.Domain.Identity;
using Jhinuk.Infrastructure.BackgroundJobs;
using Jhinuk.Infrastructure.Crm;
using Jhinuk.Infrastructure.Identity;
using Jhinuk.Infrastructure.Persistence;
using Jhinuk.Infrastructure.Persistence.Seeding;
using Jhinuk.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Jhinuk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool runBackgroundJobs = true)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured (see appsettings.Local.json.example).");

        services.AddScoped<AuditingInterceptor>();
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<AuditingInterceptor>())
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
        });
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                // Minimal static policy; the configurable policy (Settings → Security) is enforced by AuthService.
                options.Password.RequiredLength = 6;
                options.Password.RequireDigit = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = false; // phone-only accounts have no email; uniqueness is checked in code
                options.User.AllowedUserNameCharacters += "+";
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 100; // lockout handled with configurable thresholds
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.Configure<AppUrlOptions>(configuration.GetSection(AppUrlOptions.Section));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.Section));

        services.AddSingleton<TokenService>();
        services.AddSingleton<SessionValidator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IUserAccountManager, UserAccountManager>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<IExportService, ExportService>();
        services.AddSingleton<ITabularFileReader, TabularFileReader>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        services.AddHttpClient<IExternalTokenValidator, ExternalTokenValidator>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddHttpClient<ISmsSender, HttpSmsSender>(c => c.Timeout = TimeSpan.FromSeconds(20));
        services.AddHttpClient<IGeoLocator, IpApiGeoLocator>(c => c.Timeout = TimeSpan.FromSeconds(3));
        services.AddHttpClient<IApifyClient, ApifyClient>(c => c.Timeout = TimeSpan.FromSeconds(120));

        services.AddScoped<EssentialDataSeeder>();
        services.AddScoped<DevelopmentDataSeeder>();
        services.AddScoped<DatabaseInitializer>();

        if (runBackgroundJobs)
        {
            services.AddHostedService<FollowUpReminderJob>();
            services.AddHostedService<ApifyImportJob>();
        }
        return services;
    }
}
