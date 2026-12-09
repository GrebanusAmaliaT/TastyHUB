using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TastyHub.Application.Common;

namespace TastyHub.Infrastructure.Email;

public class SmtpOptions
{
    public const string Section = "Smtp";
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "TastyHUB <no-reply@tastyhub.local>";
    public string DevOutbox { get; set; } = ".mail";
}

/// <summary>Trimite emailurile prin SMTP (serviciu extern gratuit, configurat în appsettings / variabile de mediu).</summary>
public class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var o = options.Value;
        using var msg = new MailMessage { From = new MailAddress(o.From.Contains('<') ? o.From.Split('<', '>')[1] : o.From, "TastyHUB"),
            Subject = subject, Body = htmlBody, IsBodyHtml = true };
        msg.To.Add(to);
        using var client = new SmtpClient(o.Host!, o.Port) { EnableSsl = true };
        if (!string.IsNullOrEmpty(o.User)) client.Credentials = new NetworkCredential(o.User, o.Password ?? "");
        await client.SendMailAsync(msg, ct);
    }
}

/// <summary>Fără SMTP configurat: emailul e scris în log și într-un fișier din folderul .mail (demo / dezvoltare).</summary>
public class DevEmailSender(IOptions<SmtpOptions> options, ILogger<DevEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        logger.LogInformation("[email dev] Către {To}: {Subject}\n{Body}", to, subject, htmlBody);
        var dir = Path.GetFullPath(options.Value.DevOutbox);
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.html"),
            $"<h3>{subject}</h3><p>Către: {to}</p>{htmlBody}", ct);
    }
}
