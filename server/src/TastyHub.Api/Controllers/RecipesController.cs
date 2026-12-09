using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;

namespace TastyHub.Api.Controllers;

[ApiController, Route("api/recipes"), Tags("Recipes")]
public class RecipesController(RecipeService recipes) : ControllerBase
{
    [HttpGet("{id:int}")]
    public Task<RecipeDetailDto> Get(int id, CancellationToken ct) => recipes.GetAsync(id, ct);

    /// <summary>Publică o rețetă (vizibilă imediat, după validarea automată).</summary>
    [Authorize, HttpPost]
    public async Task<ActionResult<RecipeDetailDto>> Create(RecipeInput input, CancellationToken ct)
    {
        var r = await recipes.CreateAsync(input, ct);
        return CreatedAtAction(nameof(Get), new { id = r.Id }, r);
    }

    [Authorize, HttpPut("{id:int}")]
    public Task<RecipeDetailDto> Update(int id, RecipeInput input, CancellationToken ct) => recipes.UpdateAsync(id, input, ct);

    [Authorize, HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await recipes.DeleteOwnAsync(id, ct); return NoContent(); }

    /// <summary>O singură fotografie JPEG/PNG de cel mult 5 MB (se verifică tipul real și dimensiunea).</summary>
    [Authorize, HttpPost("{id:int}/photo"), RequestSizeLimit(6 * 1024 * 1024), Consumes("multipart/form-data")]
    public async Task<ActionResult<object>> Photo(int id, IFormFile photo, CancellationToken ct)
    {
        await using var s = photo.OpenReadStream();
        var url = await recipes.SetPhotoAsync(id, s, photo.Length, ct);
        return Ok(new { photoUrl = url });
    }

    [Authorize, HttpDelete("{id:int}/photo")]
    public async Task<IActionResult> RemovePhoto(int id, CancellationToken ct) { await recipes.RemovePhotoAsync(id, ct); return NoContent(); }

    [HttpGet("{id:int}/reviews")]
    public Task<List<ReviewDto>> Reviews(int id, CancellationToken ct) => recipes.ReviewsAsync(id, ct);

    /// <summary>Adaugă sau modifică evaluarea proprie (1–5 stele + comentariu).</summary>
    [Authorize, HttpPost("{id:int}/reviews")]
    public Task<ReviewDto> Review(int id, ReviewInput input, CancellationToken ct) => recipes.UpsertReviewAsync(id, input, ct);
}

/// <summary>Marcajul „Am gătit-o”, care alimentează gamificarea (diagrama 8.4).</summary>
[ApiController, Route("api/recipes/{id:int}/cooked"), Tags("Cooked"), Authorize]
public class CookedController(RecipeService recipes) : ControllerBase
{
    [HttpPost]
    public Task<CookResultDto> Mark(int id, CookInput input, CancellationToken ct) => recipes.MarkCookedAsync(id, input, ct);
}
