using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;

namespace TastyHub.Api.Controllers;

/// <summary>Date de referință: dicționar, categorii, alergeni, unități, niveluri; pagina principală.</summary>
[ApiController, Route("api"), Tags("Meta")]
public class MetaController(IngredientService ingredients, HomeService home) : ControllerBase
{
    [HttpGet("meta")]
    public Task<MetaDto> Meta(CancellationToken ct) => ingredients.MetaAsync(ct);

    /// <summary>Dicționarul complet (încărcat o dată în client pentru autocompletare).</summary>
    [HttpGet("ingredients"), ResponseCache(Duration = 60)]
    public Task<List<IngredientDto>> Ingredients(CancellationToken ct) => ingredients.AllAsync(ct);

    /// <summary>Autocompletare tolerantă la diacritice și greșeli de tastare (pg_trgm).</summary>
    [HttpGet("ingredients/suggest")]
    public Task<List<IngredientDto>> Suggest([FromQuery] string q, [FromQuery] int take = 10, CancellationToken ct = default) =>
        ingredients.SuggestAsync(q ?? "", take, ct);

    [HttpGet("home")]
    public Task<HomeDto> Home(CancellationToken ct) => home.GetAsync(ct);

    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok" });
}
