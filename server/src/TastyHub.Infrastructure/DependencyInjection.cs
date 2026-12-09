using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Infrastructure.Email;
using TastyHub.Infrastructure.Identity;
using TastyHub.Infrastructure.Persistence;
using TastyHub.Infrastructure.Seed;
using TastyHub.Infrastructure.Storage;

namespace TastyHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
                 ?? "Host=localhost;Port=5432;Database=tastyhub;Username=postgres;Password=postgres";
        services.AddDbContext<AppDbContext>(o => o
            .UseNpgsql(cs, npg => npg.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IMatchingQuery, MatchingQuery>();

        services.AddIdentityCore<AppIdentityUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = PasswordRules.MinLength;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                // RC8: blocarea temporară a contului după 5 parole greșite
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<RomanianIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
        services.Configure<GamificationOptions>(config.GetSection(GamificationOptions.Section));
        services.Configure<ImageStorageOptions>(config.GetSection(ImageStorageOptions.Section));
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        services.AddScoped<JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddSingleton<IImageStorage, FileImageStorage>();
        if (!string.IsNullOrWhiteSpace(config["Smtp:Host"])) services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else services.AddSingleton<IEmailSender, DevEmailSender>();
        services.AddTransient<DataSeeder>();
        return services;
    }
}
