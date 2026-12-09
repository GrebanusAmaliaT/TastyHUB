using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;

namespace TastyHub.Api.Controllers;

[ApiController, Route("api/pantry"), Tags("Pantry"), Authorize]
public class PantryController(PantryService pantry) : ControllerBase
{
    [HttpGet] public Task<PantryDto> Get(CancellationToken ct) => pantry.GetAsync(ct);
    [HttpPut] public Task<PantryDto> Replace(PantryUpdate input, CancellationToken ct) => pantry.ReplaceAsync(input, ct);
    /// <summary>Mută cămara temporară a vizitatorului în cont.</summary>
    [HttpPost("merge")] public Task<PantryDto> Merge(PantryUpdate input, CancellationToken ct) => pantry.MergeAsync(input, ct);
    [HttpPost("{ingredientId:int}")] public async Task<IActionResult> Add(int ingredientId, CancellationToken ct) { await pantry.AddAsync(ingredientId, ct); return NoContent(); }
    [HttpDelete("{ingredientId:int}")] public async Task<IActionResult> Remove(int ingredientId, CancellationToken ct) { await pantry.RemoveAsync(ingredientId, ct); return NoContent(); }
}

[ApiController, Route("api/profile"), Tags("Profile"), Authorize]
public class ProfileController(ProfileService profiles) : ControllerBase
{
    [HttpGet] public Task<ProfileDto> Get(CancellationToken ct) => profiles.GetAsync(ct);
    [HttpPut] public Task<ProfileDto> Update(ProfileUpdate input, CancellationToken ct) => profiles.UpdateAsync(input, ct);
    /// <summary>Istoricul punctelor (tab-ul „Istoric puncte”).</summary>
    [HttpGet("points")] public Task<PagedResult<PointTransactionDto>> Points([FromQuery] int page = 1, CancellationToken ct = default) => profiles.PointsAsync(page, ct);
    /// <summary>Ștergerea contului (GDPR): datele personale sunt anonimizate.</summary>
    [HttpDelete] public async Task<IActionResult> Delete(CancellationToken ct) { await profiles.DeleteAccountAsync(ct); return NoContent(); }
    [HttpPost("influencer-application")]
    public Task<InfluencerApplicationDto> Apply(InfluencerApplicationInput input, CancellationToken ct) => profiles.ApplyInfluencerAsync(input, ct);
}

[ApiController, Route("api/users"), Tags("Users")]
public class UsersController(ProfileService profiles) : ControllerBase
{
    [HttpGet("{id:int}")] public Task<PublicProfileDto> Get(int id, CancellationToken ct) => profiles.PublicAsync(id, ct);
    /// <summary>„Bucătarii comunității” (nivel Chef executiv).</summary>
    [HttpGet("community-chefs")] public Task<List<UserSummaryDto>> Chefs(CancellationToken ct) => profiles.CommunityChefsAsync(ct);
    [HttpGet("influencers")] public Task<List<UserSummaryDto>> Influencers(CancellationToken ct) => profiles.InfluencersAsync(ct);
}

[ApiController, Route("api/notifications"), Tags("Notifications"), Authorize]
public class NotificationsController(NotificationService notifications) : ControllerBase
{
    [HttpGet] public Task<List<NotificationDto>> List([FromQuery] int take = 50, CancellationToken ct = default) => notifications.ListAsync(take, ct);
    [HttpGet("unread-count")] public async Task<object> Unread(CancellationToken ct) => new { count = await notifications.UnreadCountAsync(ct) };
    [HttpPost("{id:int}/read")] public async Task<IActionResult> Read(int id, CancellationToken ct) { await notifications.MarkReadAsync(id, ct); return NoContent(); }
    [HttpPost("read-all")] public async Task<IActionResult> ReadAll(CancellationToken ct) { await notifications.MarkAllReadAsync(ct); return NoContent(); }
}

[ApiController, Route("api/collections"), Tags("Collections")]
public class CollectionsController(CollectionService collections) : ControllerBase
{
    [Authorize, HttpGet] public Task<List<CollectionDto>> Mine(CancellationToken ct) => collections.MineAsync(ct);
    [HttpGet("{id:int}")] public Task<CollectionDetailDto> Get(int id, CancellationToken ct) => collections.GetAsync(id, ct);
    [Authorize, HttpPost] public Task<CollectionDto> Create(CollectionInput input, CancellationToken ct) => collections.CreateAsync(input, ct);
    [Authorize, HttpPut("{id:int}")] public Task<CollectionDto> Update(int id, CollectionInput input, CancellationToken ct) => collections.UpdateAsync(id, input, ct);
    [Authorize, HttpDelete("{id:int}")] public async Task<IActionResult> Delete(int id, CancellationToken ct) { await collections.DeleteAsync(id, ct); return NoContent(); }
    [Authorize, HttpPost("{id:int}/recipes/{recipeId:int}")]
    public async Task<IActionResult> AddRecipe(int id, int recipeId, CancellationToken ct) { await collections.AddRecipeAsync(id, recipeId, ct); return NoContent(); }
    [Authorize, HttpDelete("{id:int}/recipes/{recipeId:int}")]
    public async Task<IActionResult> RemoveRecipe(int id, int recipeId, CancellationToken ct) { await collections.RemoveRecipeAsync(id, recipeId, ct); return NoContent(); }
}

[ApiController, Route("api/reports"), Tags("Reports"), Authorize]
public class ReportsController(ReportService reports) : ControllerBase
{
    /// <summary>Raportează o rețetă sau o evaluare; la 3 raportări de la utilizatori diferiți conținutul e ascuns automat.</summary>
    [HttpPost] public async Task<object> Create(ReportInput input, CancellationToken ct) => new { hidden = await reports.CreateAsync(input, ct) };
}
