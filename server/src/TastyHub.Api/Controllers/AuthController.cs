using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;

namespace TastyHub.Api.Controllers;

/// <summary>Autentificare: cont nou (cu consimțământ GDPR), conectare, resetarea parolei.</summary>
[ApiController, Route("api/auth"), Tags("Auth")]
public class AuthController(IAuthService auth, ICurrentUser current, IConfiguration config) : ControllerBase
{
    [HttpPost("register")]
    public Task<AuthResponse> Register(RegisterInput input, CancellationToken ct) => auth.RegisterAsync(input, ct);

    [HttpPost("login")]
    public Task<AuthResponse> Login(LoginInput input, CancellationToken ct) => auth.LoginAsync(input, ct);

    /// <summary>Datele contului curent și un token proaspăt (rolurile actualizate).</summary>
    [Authorize, HttpGet("me")]
    public Task<AuthResponse> Me(CancellationToken ct) => auth.RefreshAsync(current.UserId!.Value, ct);

    [HttpPost("forgot-password")]
    public Task<ForgotPasswordResponse> Forgot(ForgotPasswordInput input, CancellationToken ct)
    {
        // Linkul din email se construiește doar din adrese de încredere: headerul Origin e acceptat numai dacă apare în
        // Cors:Origins (altfel oricine ar putea trimite victimei un link valid către site-ul lui).
        var trusted = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        var origin = Request.Headers.Origin.FirstOrDefault();
        if (origin is null || !trusted.Contains(origin.TrimEnd('/'), StringComparer.OrdinalIgnoreCase))
            origin = config["App:ClientUrl"] ?? $"{Request.Scheme}://{Request.Host}";
        return auth.ForgotPasswordAsync(input, origin, ct);
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> Reset(ResetPasswordInput input, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(input, ct);
        return NoContent();
    }
}
