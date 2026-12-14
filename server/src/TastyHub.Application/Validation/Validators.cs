using FluentValidation;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;

namespace TastyHub.Application.Validation;

// Aceleași reguli sunt oglindite în formularele reactive din client (client/src/app/shared/validation.ts).

public class RecipeInputValidator : AbstractValidator<RecipeInput>
{
    public const int MaxSteps = 30, MaxIngredients = 40;

    public RecipeInputValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Titlul este obligatoriu.")
            .MinimumLength(3).WithMessage("Titlul trebuie să aibă cel puțin 3 caractere.")
            .MaximumLength(120).WithMessage("Titlul poate avea cel mult 120 de caractere.");
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Alege o categorie.");
        RuleFor(x => x.PrepMinutes).InclusiveBetween(1, 600).WithMessage("Timpul de preparare trebuie să fie între 1 și 600 de minute.");
        RuleFor(x => x.Difficulty).InclusiveBetween(1, 3).WithMessage("Alege dificultatea.");
        RuleFor(x => x.CostLevel).InclusiveBetween(1, 3).WithMessage("Alege costul.");
        RuleFor(x => x.Servings).InclusiveBetween(1, 20).WithMessage("Numărul de porții trebuie să fie între 1 și 20.");
        RuleFor(x => x.Description).MaximumLength(1000).WithMessage("Descrierea poate avea cel mult 1000 de caractere.");
        RuleFor(x => x.Ingredients).NotNull().Must(l => l.Count >= 2).WithMessage("Adaugă cel puțin 2 ingrediente.")
            .Must(l => l is null || l.Count <= MaxIngredients).WithMessage($"Poți adăuga cel mult {MaxIngredients} de ingrediente.")
            .Must(l => l is null || l.Where(i => i.IngredientId.HasValue).GroupBy(i => i.IngredientId).All(g => g.Count() == 1))
            .WithMessage("Același ingredient apare de două ori.");
        RuleForEach(x => x.Ingredients).ChildRules(i =>
        {
            i.RuleFor(x => x).Must(x => x.IngredientId.HasValue || !string.IsNullOrWhiteSpace(x.FreeTextName))
                .WithName("ingredient").WithMessage("Alege ingredientul din listă sau scrie-l liber.");
            i.RuleFor(x => x.FreeTextName).MaximumLength(60).WithMessage("Numele ingredientului poate avea cel mult 60 de caractere.")
                .MinimumLength(2).When(x => !x.IngredientId.HasValue && !string.IsNullOrEmpty(x.FreeTextName))
                .WithMessage("Numele ingredientului trebuie să aibă cel puțin 2 caractere.");
            i.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("Cantitatea trebuie să fie pozitivă.")
                .LessThanOrEqualTo(10000).WithMessage("Cantitatea este prea mare.");
            i.RuleFor(x => x.Unit).Must(Units.IsValid).WithMessage("Alege o unitate de măsură din listă.");
        });
        RuleFor(x => x.Steps).NotNull().Must(s => s.Count(t => !string.IsNullOrWhiteSpace(t)) >= 1).WithMessage("Adaugă cel puțin un pas.")
            .Must(s => s is null || s.Count <= MaxSteps).WithMessage($"Poți adăuga cel mult {MaxSteps} de pași.");
        RuleForEach(x => x.Steps).Must(s => (s?.Trim().Length ?? 0) >= 5).WithMessage("Fiecare pas trebuie să aibă cel puțin 5 caractere.")
            .MaximumLength(1000).WithMessage("Un pas poate avea cel mult 1000 de caractere.");
        RuleFor(x => x.RightsConfirmed).Equal(true).WithMessage("Confirmă că ești autorul rețetei sau că ai dreptul să o publici.");
    }
}

public class ReviewInputValidator : AbstractValidator<ReviewInput>
{
    public ReviewInputValidator()
    {
        RuleFor(x => x.Stars).InclusiveBetween(1, 5).WithMessage("Alege între 1 și 5 stele.");
        RuleFor(x => x.Comment).MaximumLength(1000).WithMessage("Comentariul poate avea cel mult 1000 de caractere.");
    }
}

public class CollectionInputValidator : AbstractValidator<CollectionInput>
{
    public CollectionInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Numele colecției este obligatoriu.")
            .MaximumLength(60).WithMessage("Numele poate avea cel mult 60 de caractere.");
    }
}

public class ProfileUpdateValidator : AbstractValidator<ProfileUpdate>
{
    public ProfileUpdateValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().WithMessage("Numele afișat este obligatoriu.")
            .MinimumLength(2).WithMessage("Numele afișat trebuie să aibă cel puțin 2 caractere.")
            .MaximumLength(40).WithMessage("Numele afișat poate avea cel mult 40 de caractere.");
        RuleFor(x => x.SocialLink).MaximumLength(200).WithMessage("Linkul poate avea cel mult 200 de caractere.")
            .Must(BeUrl).When(x => !string.IsNullOrWhiteSpace(x.SocialLink)).WithMessage("Linkul trebuie să înceapă cu http:// sau https://.");
    }
    internal static bool BeUrl(string? s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https");
}

public class InfluencerApplicationValidator : AbstractValidator<InfluencerApplicationInput>
{
    public InfluencerApplicationValidator()
    {
        RuleFor(x => x.SocialLinks).NotEmpty().WithMessage("Adaugă cel puțin un link către rețelele tale.")
            .MaximumLength(500).WithMessage("Linkurile pot avea cel mult 500 de caractere.");
        RuleFor(x => x.Followers).GreaterThanOrEqualTo(0).When(x => x.Followers.HasValue).WithMessage("Numărul de urmăritori nu poate fi negativ.");
        RuleFor(x => x.Motivation).NotEmpty().WithMessage("Spune-ne pe scurt ce provocări ai organiza.")
            .MinimumLength(20).WithMessage("Motivația trebuie să aibă cel puțin 20 de caractere.")
            .MaximumLength(1000).WithMessage("Motivația poate avea cel mult 1000 de caractere.");
    }
}

public class ChallengeInputValidator : AbstractValidator<ChallengeInput>
{
    public ChallengeInputValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Tema provocării este obligatorie.")
            .MinimumLength(5).WithMessage("Tema trebuie să aibă cel puțin 5 caractere.")
            .MaximumLength(100).WithMessage("Tema poate avea cel mult 100 de caractere.");
        RuleFor(x => x.Description).MaximumLength(1000).WithMessage("Descrierea poate avea cel mult 1000 de caractere.");
        RuleFor(x => x.RuleType).Must(t => Enum.TryParse<ChallengeRuleType>(t, out _)).WithMessage("Alege o regulă.");
        RuleFor(x => x.RuleValue).Must(v => int.TryParse(v, out var n) && n is >= 1 and <= 30)
            .When(x => x.RuleType == nameof(ChallengeRuleType.MaxMainIngredients))
            .WithMessage("Numărul maxim de ingrediente trebuie să fie între 1 și 30.");
        RuleFor(x => x.RuleValue).Must(v => int.TryParse(v, out var n) && n is >= 5 and <= 600)
            .When(x => x.RuleType == nameof(ChallengeRuleType.MaxMinutes))
            .WithMessage("Timpul maxim trebuie să fie între 5 și 600 de minute.");
        RuleFor(x => x.RuleValue).Must(v => int.TryParse(v, out var n) && n > 0)
            .When(x => x.RuleType == nameof(ChallengeRuleType.Category))
            .WithMessage("Alege categoria.");
        RuleFor(x => x.DurationDays).InclusiveBetween(1, 30).When(x => x.DurationDays.HasValue && x.EndsAt is null)
            .WithMessage("Durata trebuie să fie între 1 și 30 de zile.");
        RuleFor(x => x).Must(x => x.EndsAt is null || x.EndsAt > (x.StartsAt ?? DateTime.UtcNow))
            .WithName("endsAt").WithMessage("Data de final trebuie să fie după data de început.");
    }
}

public class ReportInputValidator : AbstractValidator<ReportInput>
{
    public ReportInputValidator()
    {
        RuleFor(x => x.TargetType).Must(t => t is "recipe" or "review").WithMessage("Tip de conținut invalid.");
        RuleFor(x => x.TargetId).GreaterThan(0).WithMessage("Conținutul raportat nu există.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Alege sau scrie motivul raportării.")
            .MinimumLength(3).WithMessage("Motivul trebuie să aibă cel puțin 3 caractere.")
            .MaximumLength(300).WithMessage("Motivul poate avea cel mult 300 de caractere.");
    }
}

public class AdminIngredientInputValidator : AbstractValidator<AdminIngredientInput>
{
    public AdminIngredientInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Numele ingredientului este obligatoriu.")
            .MaximumLength(60).WithMessage("Numele poate avea cel mult 60 de caractere.");
        RuleFor(x => x.Category).NotEmpty().WithMessage("Categoria este obligatorie.").MaximumLength(60).WithMessage("Categoria poate avea cel mult 60 de caractere.");
        RuleForEach(x => x.Synonyms).NotEmpty().WithMessage("Sinonimul nu poate fi gol.").MaximumLength(60).WithMessage("Un sinonim poate avea cel mult 60 de caractere.");
    }
}

public class CategoryInputValidator : AbstractValidator<CategoryInput>
{
    public CategoryInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Numele categoriei este obligatoriu.").MaximumLength(60)
            .WithMessage("Numele poate avea cel mult 60 de caractere.");
    }
}

public class ThemeProposalValidator : AbstractValidator<ThemeProposalInput>
{
    public ThemeProposalValidator()
    {
        RuleFor(x => x.InfluencerId).GreaterThan(0).WithMessage("Alege un Influencer.");
        RuleFor(x => x.Theme).NotEmpty().WithMessage("Scrie tema propusă.").MinimumLength(5).WithMessage("Tema trebuie să aibă cel puțin 5 caractere.")
            .MaximumLength(150).WithMessage("Tema poate avea cel mult 150 de caractere.");
    }
}
