using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TastyHub.Application.Common;
using TastyHub.Application.Services;
using TastyHub.Domain.Events;
using TastyHub.Domain.Rules;

namespace TastyHub.Application;

/// <summary>Permite seed-ului să folosească un ceas simulat în scope-ul curent.</summary>
public class ClockOverride { public IClock? Clock { get; set; } }

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<SystemClock>();
        services.AddScoped<ClockOverride>();
        services.AddScoped<IClock>(sp => sp.GetRequiredService<ClockOverride>().Clock ?? sp.GetRequiredService<SystemClock>());
        services.AddSingleton(sp => new LevelPolicy(sp.GetRequiredService<IOptions<GamificationOptions>>().Value.LevelThresholds));
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<RewardLog>();
        services.AddScoped<CardMapper>();
        services.AddScoped<IngredientGraph>();
        services.AddScoped<NotificationService>();
        services.AddScoped<GamificationService>();
        services.AddScoped<IDomainEventHandler<RetetaGatita>>(sp => sp.GetRequiredService<GamificationService>());
        services.AddScoped<IDomainEventHandler<EvaluareAdaugata>>(sp => sp.GetRequiredService<GamificationService>());
        services.AddScoped<IDomainEventHandler<InscriereProvocare>>(sp => sp.GetRequiredService<GamificationService>());
        services.AddScoped<IDomainEventHandler<ProvocareIncheiata>>(sp => sp.GetRequiredService<GamificationService>());
        services.AddScoped<IDomainEventHandler<RetetaPublicata>>(sp => sp.GetRequiredService<GamificationService>());
        services.AddScoped<IngredientService>();
        services.AddScoped<MatchingService>();
        services.AddScoped<PantryService>();
        services.AddScoped<RecipeService>();
        services.AddScoped<ChallengeService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<CollectionService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AdminService>();
        services.AddScoped<HomeService>();
        // Orice regulă fără mesaj propriu primește mesajul implicit în română, nu în engleză (RC2).
        ValidatorOptions.Global.LanguageManager.Culture = new System.Globalization.CultureInfo("ro");
        services.AddValidatorsFromAssemblyContaining<Validation.RecipeInputValidator>(ServiceLifetime.Singleton);
        return services;
    }
}

/// <summary>Dispecer de evenimente de domeniu în același proces (fără RabbitMQ).</summary>
public class DomainEventDispatcher(IServiceProvider sp) : IDomainEventDispatcher
{
    public async Task DispatchAsync<TEvent>(TEvent ev, CancellationToken ct = default) where TEvent : IDomainEvent
    {
        foreach (var h in sp.GetServices<IDomainEventHandler<TEvent>>())
            await h.HandleAsync(ev, ct);
    }
}
