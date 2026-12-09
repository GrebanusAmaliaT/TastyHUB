using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;

namespace TastyHub.Application.Services;

/// <summary>Notificări în aplicație: tabel + endpoint, citite la încărcarea paginii (fără SignalR).</summary>
public class NotificationService(IAppDbContext db, IClock clock, ICurrentUser current)
{
    public void Notify(int userId, string type, string message, string? link = null)
    {
        db.Notifications.Add(new Notification
        {
            UserId = userId, Type = type, Message = message, Link = link, IsRead = false, CreatedAt = clock.UtcNow
        });
    }

    private int Me => current.UserId ?? throw new UnauthorizedAppException();

    private async Task<IQueryable<Notification>> MineAsync(CancellationToken ct)
    {
        var me = Me;
        var simple = await db.Members.Where(u => u.Id == me).Select(u => u.SimpleMode).FirstAsync(ct);
        var q = db.Notifications.Where(n => n.UserId == me);
        if (simple) q = q.Where(n => !NotificationTypes.Gamification.Contains(n.Type));
        return q;
    }

    public async Task<List<NotificationDto>> ListAsync(int take, CancellationToken ct)
    {
        var q = await MineAsync(ct);
        return await q.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(Math.Clamp(take, 1, 200))
            .Select(n => new NotificationDto(n.Id, n.Type, n.Message, n.Link, n.IsRead, n.CreatedAt)).ToListAsync(ct);
    }

    public async Task<int> UnreadCountAsync(CancellationToken ct)
    {
        var q = await MineAsync(ct);
        return await q.CountAsync(n => !n.IsRead, ct);
    }

    public async Task MarkReadAsync(int id, CancellationToken ct)
    {
        var me = Me;
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == me, ct) ?? throw new NotFoundException("Notificarea nu există.");
        n.IsRead = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(CancellationToken ct)
    {
        var me = Me;
        var list = await db.Notifications.Where(x => x.UserId == me && !x.IsRead).ToListAsync(ct);
        foreach (var n in list) n.IsRead = true;
        await db.SaveChangesAsync(ct);
    }
}
