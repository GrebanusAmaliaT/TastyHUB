using FluentValidation;

namespace TastyHub.Application.Dtos;

public record RegisterInput(string Email, string Password, string DisplayName, bool GdprConsent, List<int>? PantryIngredientIds);
public record LoginInput(string Email, string Password);
public record ForgotPasswordInput(string Email);
public record ResetPasswordInput(string Email, string Token, string NewPassword);
public record MeDto(int Id, string DisplayName, string Email, string[] Roles, bool SimpleMode, int TotalPoints, int Level, string LevelName, bool IsInfluencer);
public record AuthResponse(string Token, DateTime ExpiresAt, MeDto User);
public record ForgotPasswordResponse(string Message, string? DevResetLink);

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterInput input, CancellationToken ct);
    Task<AuthResponse> LoginAsync(LoginInput input, CancellationToken ct);
    Task<AuthResponse> RefreshAsync(int userId, CancellationToken ct);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordInput input, string clientBaseUrl, CancellationToken ct);
    Task ResetPasswordAsync(ResetPasswordInput input, CancellationToken ct);
}

public static class PasswordRules
{
    public const int MinLength = 8;
    public const string Message = "Parola trebuie să aibă cel puțin 8 caractere, dintre care cel puțin o literă și o cifră.";
    public static bool IsValid(string? p) => p is not null && p.Length >= MinLength && p.Any(char.IsLetter) && p.Any(char.IsDigit);
}

public class RegisterInputValidator : AbstractValidator<RegisterInput>
{
    public RegisterInputValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Emailul este obligatoriu.")
            .EmailAddress().WithMessage("Introdu o adresă de email validă.").MaximumLength(120).WithMessage("Emailul poate avea cel mult 120 de caractere.");
        RuleFor(x => x.Password).Must(PasswordRules.IsValid).WithMessage(PasswordRules.Message);
        RuleFor(x => x.DisplayName).NotEmpty().WithMessage("Numele afișat este obligatoriu.")
            .MinimumLength(2).WithMessage("Numele afișat trebuie să aibă cel puțin 2 caractere.")
            .MaximumLength(40).WithMessage("Numele afișat poate avea cel mult 40 de caractere.");
        RuleFor(x => x.GdprConsent).Equal(true).WithMessage("Trebuie să fii de acord cu prelucrarea datelor personale pentru a-ți crea un cont.");
    }
}

public class LoginInputValidator : AbstractValidator<LoginInput>
{
    public LoginInputValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Emailul este obligatoriu.").EmailAddress().WithMessage("Introdu o adresă de email validă.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Parola este obligatorie.");
    }
}

public class ForgotPasswordInputValidator : AbstractValidator<ForgotPasswordInput>
{
    public ForgotPasswordInputValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Emailul este obligatoriu.").EmailAddress().WithMessage("Introdu o adresă de email validă.");
    }
}

public class ResetPasswordInputValidator : AbstractValidator<ResetPasswordInput>
{
    public ResetPasswordInputValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Emailul este obligatoriu.").EmailAddress().WithMessage("Introdu o adresă de email validă.");
        RuleFor(x => x.Token).NotEmpty().WithMessage("Linkul de resetare este invalid.");
        RuleFor(x => x.NewPassword).Must(PasswordRules.IsValid).WithMessage(PasswordRules.Message);
    }
}
