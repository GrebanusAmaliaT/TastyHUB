using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;
using TastyHub.Infrastructure.Persistence;

namespace TastyHub.Infrastructure.Identity;

public class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "TastyHUB";
    public string Audience { get; set; } = "TastyHUB";
    public string Key { get; set; } = "";
    public int ExpiryHours { get; set; } = 72;
}

public class JwtTokenService(IOptions<JwtOptions> options, IClock clock)
{
    public (string Token, DateTime Expires) Create(AppIdentityUser user, IEnumerable<string> roles)
    {
        var o = options.Value;
        var expires = clock.UtcNow.AddHours(o.ExpiryHours);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new("name", user.Profile.DisplayName),
            new("stamp", user.SecurityStamp ?? ""),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(o.Issuer, o.Audience, claims, clock.UtcNow, expires, creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

/// <summary>Mesajele de eroare Identity, în limba română.</summary>
public class RomanianIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DuplicateEmail(string email) => new() { Code = nameof(DuplicateEmail), Description = "Există deja un cont cu acest email." };
    public override IdentityError DuplicateUserName(string userName) => new() { Code = nameof(DuplicateUserName), Description = "Există deja un cont cu acest email." };
    public override IdentityError InvalidEmail(string? email) => new() { Code = nameof(InvalidEmail), Description = "Adresa de email nu este validă." };
    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = PasswordRules.Message };
    public override IdentityError PasswordRequiresDigit() => new() { Code = nameof(PasswordRequiresDigit), Description = PasswordRules.Message };
    public override IdentityError PasswordRequiresLower() => new() { Code = nameof(PasswordRequiresLower), Description = PasswordRules.Message };
    public override IdentityError InvalidToken() => new() { Code = nameof(InvalidToken), Description = "Linkul de resetare a expirat sau este invalid." };
    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "A apărut o eroare. Încearcă din nou." };
}

public class AuthService(
    UserManager<AppIdentityUser> users, AppDbContext db, JwtTokenService jwt, IClock clock, LevelPolicy levels,
    IEmailSender email, IHostEnvironment env, ILogger<AuthService> logger) : IAuthService
{
    private async Task<AuthResponse> ResponseAsync(AppIdentityUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var (token, exp) = jwt.Create(user, roles);
        var p = user.Profile;
        return new AuthResponse(token, exp, new MeDto(user.Id, p.DisplayName, user.Email ?? "", roles.ToArray(), p.SimpleMode,
            p.TotalPoints, p.Level, levels.NameOf(p.Level), roles.Contains(Roles.Influencer)));
    }

    private Task<AppIdentityUser?> FindAsync(string email) =>
        users.Users.Include(u => u.Profile).FirstOrDefaultAsync(u => u.NormalizedEmail == users.NormalizeEmail(email.Trim()));

    public async Task<AuthResponse> RegisterAsync(RegisterInput input, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var user = new AppIdentityUser
        {
            UserName = input.Email.Trim(), Email = input.Email.Trim(), EmailConfirmed = true,
            Profile = new User { DisplayName = input.DisplayName.Trim(), GdprConsentAt = now, CreatedAt = now }
        };
        var result = await users.CreateAsync(user, input.Password);
        if (!result.Succeeded)
        {
            var field = result.Errors.Any(e => e.Code.StartsWith("Duplicate") || e.Code == "InvalidEmail") ? "email" : "password";
            throw new ValidationAppException(new Dictionary<string, string[]> { [field] = result.Errors.Select(e => e.Description).Distinct().ToArray() },
                result.Errors.First().Description);
        }
        await users.AddToRoleAsync(user, Roles.Cook);
        // Cămara temporară a vizitatorului (localStorage) este mutată în cont la înregistrare.
        if (input.PantryIngredientIds is { Count: > 0 } ids)
        {
            var valid = await db.Ingredients.Where(i => ids.Contains(i.Id) && !i.IsBasic).Select(i => i.Id).ToListAsync(ct);
            foreach (var id in valid.Distinct()) db.PantryItems.Add(new PantryItem { UserId = user.Id, IngredientId = id });
            await db.SaveChangesAsync(ct);
        }
        return await ResponseAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginInput input, CancellationToken ct)
    {
        const string bad = "Emailul sau parola nu sunt corecte.";
        var user = await FindAsync(input.Email);
        if (user is null || user.Profile.DeletedAt is not null) throw new AppException(bad, 401);
        if (user.Profile.IsSuspended) throw new AppException("Contul tău a fost suspendat de administrator.", 403);
        if (await users.IsLockedOutAsync(user))
            throw new AppException("Contul este blocat temporar după 5 încercări greșite. Încearcă din nou peste 15 minute.", 423);
        if (!await users.CheckPasswordAsync(user, input.Password))
        {
            await users.AccessFailedAsync(user); // după 5 încercări contul se blochează (RC8)
            logger.LogWarning("Autentificare eșuată pentru utilizatorul {UserId}", user.Id);
            if (await users.IsLockedOutAsync(user))
                throw new AppException("Ai greșit parola de 5 ori. Contul este blocat temporar pentru 15 minute.", 423);
            throw new AppException(bad, 401);
        }
        await users.ResetAccessFailedCountAsync(user);
        return await ResponseAsync(user);
    }

    public async Task<AuthResponse> RefreshAsync(int userId, CancellationToken ct)
    {
        var user = await users.Users.Include(u => u.Profile).FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new UnauthorizedAppException();
        if (user.Profile.DeletedAt is not null || user.Profile.IsSuspended) throw new UnauthorizedAppException("Contul nu mai este activ.");
        return await ResponseAsync(user);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordInput input, string clientBaseUrl, CancellationToken ct)
    {
        const string msg = "Dacă există un cont cu acest email, ți-am trimis un link de resetare a parolei.";
        var user = await FindAsync(input.Email);
        if (user is null || user.Profile.DeletedAt is not null) return new ForgotPasswordResponse(msg, null);
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = $"{clientBaseUrl.TrimEnd('/')}/resetare-parola?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        await email.SendAsync(user.Email!, "Resetarea parolei TastyHUB",
            $"<p>Bună, {System.Net.WebUtility.HtmlEncode(user.Profile.DisplayName)}!</p><p>Ca să îți setezi o parolă nouă, deschide linkul: <a href=\"{link}\">{link}</a></p>", ct);
        return new ForgotPasswordResponse(msg, env.IsDevelopment() ? link : null);
    }

    public async Task ResetPasswordAsync(ResetPasswordInput input, CancellationToken ct)
    {
        var user = await FindAsync(input.Email) ?? throw ValidationAppException.For("token", "Linkul de resetare a expirat sau este invalid.");
        var result = await users.ResetPasswordAsync(user, input.Token, input.NewPassword);
        if (!result.Succeeded)
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                [result.Errors.Any(e => e.Code == "InvalidToken") ? "token" : "newPassword"] = result.Errors.Select(e => e.Description).Distinct().ToArray()
            }, result.Errors.First().Description);
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
    }
}

public class IdentityService(UserManager<AppIdentityUser> users, AppDbContext db) : IIdentityService
{
    public async Task<Dictionary<int, AccountInfo>> GetAccountsAsync(IEnumerable<int> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        var emails = await db.Users.Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.Email }).ToListAsync(ct);
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ids.Contains(ur.UserId) select new { ur.UserId, r.Name })
            .ToListAsync(ct);
        return emails.ToDictionary(e => e.Id, e => new AccountInfo(e.Email ?? "", roles.Where(r => r.UserId == e.Id).Select(r => r.Name!).OrderBy(n => n).ToArray()));
    }

    public async Task<List<int>> SearchAsync(string? q, CancellationToken ct = default)
    {
        var query = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var n = q.Trim().ToUpperInvariant();
            query = query.Where(u => u.NormalizedEmail!.Contains(n));
        }
        return await query.Select(u => u.Id).ToListAsync(ct);
    }

    public async Task SetRolesAsync(int userId, bool influencer, bool admin, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Utilizatorul nu există.");
        async Task Toggle(string role, bool on)
        {
            var has = await users.IsInRoleAsync(user, role);
            if (on && !has) await users.AddToRoleAsync(user, role);
            if (!on && has) await users.RemoveFromRoleAsync(user, role);
        }
        await Toggle(Roles.Cook, true);
        await Toggle(Roles.Influencer, influencer);
        await Toggle(Roles.Admin, admin);
        await users.UpdateSecurityStampAsync(user);
    }

    public async Task SetSuspendedAsync(int userId, bool suspended, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Utilizatorul nu există.");
        await users.SetLockoutEnabledAsync(user, true);
        await users.SetLockoutEndDateAsync(user, suspended ? DateTimeOffset.MaxValue : null);
        await users.UpdateSecurityStampAsync(user); // invalidează token-urile emise anterior
    }

    public async Task AnonymizeAsync(int userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Utilizatorul nu există.");
        var anon = $"sters-{userId}-{Guid.NewGuid():N}@tastyhub.invalid";
        user.Email = anon; user.UserName = anon; user.NormalizedEmail = anon.ToUpperInvariant(); user.NormalizedUserName = anon.ToUpperInvariant();
        user.PasswordHash = null; user.PhoneNumber = null;
        await users.UpdateAsync(user);
        await users.SetLockoutEnabledAsync(user, true);
        await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        await users.UpdateSecurityStampAsync(user);
    }
}
