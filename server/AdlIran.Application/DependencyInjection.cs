using AdlIran.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AdlIran.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<LookupService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<ContactService>();
        services.AddScoped<RequestService>();
        services.AddScoped<CartableService>();
        services.AddScoped<OfficeService>();
        services.AddScoped<AttachmentService>();
        services.AddScoped<AdminService>();

        return services;
    }
}
