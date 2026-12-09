using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;
using TastyHub.Domain.Entities;

namespace TastyHub.Api.Controllers;

[ApiController, Route("api/challenges"), Tags("Challenges")]
public class ChallengesController(ChallengeService challenges) : ControllerBase
{
    private const string Organizers = Roles.Influencer + "," + Roles.Admin;

    /// <param name="filter">active | viitoare | incheiate</param>
    /// <param name="ct"></param>
    [HttpGet] public Task<List<ChallengeDto>> List([FromQuery] string? filter, CancellationToken ct) => challenges.ListAsync(filter, ct);
    [HttpGet("{id:int}")] public Task<ChallengeDetailDto> Get(int id, CancellationToken ct) => challenges.GetAsync(id, ct);

    [Authorize(Roles = Organizers), HttpGet("mine")] public Task<List<ChallengeDto>> Mine(CancellationToken ct) => challenges.MineAsync(ct);
    [Authorize(Roles = Organizers), HttpPost] public Task<ChallengeDto> Create(ChallengeInput input, CancellationToken ct) => challenges.CreateAsync(input, ct);
    /// <summary>Pentru demo: trece provocarea direct în Jurizare.</summary>
    [Authorize(Roles = Organizers), HttpPost("{id:int}/close-now")] public Task<ChallengeDto> CloseNow(int id, CancellationToken ct) => challenges.CloseNowAsync(id, ct);
    [Authorize(Roles = Organizers), HttpPost("{id:int}/cancel")] public Task<ChallengeDto> Cancel(int id, CancellationToken ct) => challenges.CancelAsync(id, ct);
    [Authorize(Roles = Organizers), HttpGet("{id:int}/finalists")] public Task<List<ChallengeEntryDto>> Finalists(int id, CancellationToken ct) => challenges.FinalistsAsync(id, ct);
    [Authorize(Roles = Organizers), HttpPost("{id:int}/podium")] public Task<ChallengeDetailDto> Podium(int id, PodiumInput input, CancellationToken ct) => challenges.ConfirmPodiumAsync(id, input, ct);

    [Authorize, HttpGet("{id:int}/eligible-recipes")] public Task<List<EligibleRecipeDto>> Eligible(int id, CancellationToken ct) => challenges.EligibleRecipesAsync(id, ct);
    [Authorize, HttpPost("{id:int}/entries")] public Task<ChallengeEntryDto> Enter(int id, EnterChallengeInput input, CancellationToken ct) => challenges.EnterAsync(id, input, ct);
    /// <summary>Utilizatorii de nivel Sous-chef pot propune o temă unui Influencer.</summary>
    [Authorize, HttpPost("propose-theme")]
    public async Task<IActionResult> Propose(ThemeProposalInput input, CancellationToken ct) { await challenges.ProposeThemeAsync(input, ct); return NoContent(); }
}
