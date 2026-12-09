using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;
using TastyHub.Domain.Entities;

namespace TastyHub.Api.Controllers;

/// <summary>Panoul Administrator: raportări, dicționar, categorii, utilizatori și cereri de Influencer.</summary>
[ApiController, Route("api/admin"), Tags("Admin"), Authorize(Roles = Roles.Admin)]
public class AdminController(AdminService admin, ReportService reports) : ControllerBase
{
    [HttpGet("stats")] public Task<AdminStatsDto> Stats(CancellationToken ct) => admin.StatsAsync(ct);

    [HttpGet("reports")] public Task<List<ReportGroupDto>> Reports([FromQuery] string? status, CancellationToken ct) => reports.ListAsync(status, ct);
    /// <summary>Acțiuni: ascunde | reafiseaza | sterge | respinge.</summary>
    [HttpPost("reports/{targetType}/{targetId:int}/resolve")]
    public async Task<IActionResult> Resolve(string targetType, int targetId, ResolveReportInput input, CancellationToken ct)
    { await reports.ResolveAsync(targetType, targetId, input.Action, ct); return NoContent(); }
    [HttpDelete("recipes/{id:int}")]
    public async Task<IActionResult> DeleteRecipe(int id, CancellationToken ct) { await reports.ResolveAsync("recipe", id, "sterge", ct); return NoContent(); }

    [HttpGet("users")] public Task<PagedResult<AdminUserDto>> Users([FromQuery] string? q, [FromQuery] int page = 1, CancellationToken ct = default) => admin.UsersAsync(q, page, ct);
    [HttpPost("users/{id:int}/suspend")] public async Task<IActionResult> Suspend(int id, CancellationToken ct) { await admin.SetSuspendedAsync(id, true, ct); return NoContent(); }
    [HttpPost("users/{id:int}/unsuspend")] public async Task<IActionResult> Unsuspend(int id, CancellationToken ct) { await admin.SetSuspendedAsync(id, false, ct); return NoContent(); }
    [HttpPut("users/{id:int}/roles")] public async Task<IActionResult> SetRoles(int id, RolesInput input, CancellationToken ct) { await admin.SetRolesAsync(id, input, ct); return NoContent(); }

    [HttpGet("influencer-applications")]
    public Task<List<InfluencerApplicationDto>> Applications([FromQuery] string? status, CancellationToken ct) => admin.ApplicationsAsync(status, ct);
    [HttpPost("influencer-applications/{id:int}/approve")]
    public async Task<IActionResult> Approve(int id, CancellationToken ct) { await admin.DecideApplicationAsync(id, true, ct); return NoContent(); }
    [HttpPost("influencer-applications/{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, CancellationToken ct) { await admin.DecideApplicationAsync(id, false, ct); return NoContent(); }

    [HttpGet("ingredients")]
    public Task<PagedResult<IngredientDto>> Ingredients([FromQuery] string? q, [FromQuery] int page = 1, CancellationToken ct = default) => admin.IngredientsAsync(q, page, ct);
    [HttpPost("ingredients")] public Task<IngredientDto> CreateIngredient(AdminIngredientInput input, CancellationToken ct) => admin.SaveIngredientAsync(null, input, ct);
    [HttpPut("ingredients/{id:int}")] public Task<IngredientDto> UpdateIngredient(int id, AdminIngredientInput input, CancellationToken ct) => admin.SaveIngredientAsync(id, input, ct);
    [HttpDelete("ingredients/{id:int}")] public async Task<IActionResult> DeleteIngredient(int id, CancellationToken ct) { await admin.DeleteIngredientAsync(id, ct); return NoContent(); }
    /// <summary>Ingredientele scrise liber, care așteaptă asocierea cu dicționarul.</summary>
    [HttpGet("free-text-ingredients")] public Task<List<FreeTextIngredientDto>> FreeText(CancellationToken ct) => admin.FreeTextAsync(ct);
    [HttpPost("free-text-ingredients/map")] public async Task<object> Map(MapFreeTextInput input, CancellationToken ct) => new { updated = await admin.MapFreeTextAsync(input, ct) };

    [HttpPost("categories")] public Task<CategoryDto> CreateCategory(CategoryInput input, CancellationToken ct) => admin.SaveCategoryAsync(null, input, ct);
    [HttpPut("categories/{id:int}")] public Task<CategoryDto> UpdateCategory(int id, CategoryInput input, CancellationToken ct) => admin.SaveCategoryAsync(id, input, ct);
    [HttpDelete("categories/{id:int}")] public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct) { await admin.DeleteCategoryAsync(id, ct); return NoContent(); }
}
