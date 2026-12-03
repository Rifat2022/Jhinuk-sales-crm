using FluentValidation;
using Jhinuk.Application.Common.Behaviors;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Crm;
using Jhinuk.Application.Notifications;
using Jhinuk.Application.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Jhinuk.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<CrmAccess>();

        return services;
    }
}
