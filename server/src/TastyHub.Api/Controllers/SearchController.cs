using Microsoft.AspNetCore.Mvc;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;

namespace TastyHub.Api.Controllers;

/// <summary>„Ce pot găti?” — căutare după ingrediente, filtre, sortare, căutare textuală.</summary>
[ApiController, Route("api/search"), Tags("Search")]
public class SearchController(MatchingService matching) : ControllerBase
{
    /// <param name="request">ingredients = ID-uri canonice (repetat), k = max ingrediente lipsă (0–5), q = text în titlu,
    /// sort = match | rating | cooked | newest | time.</param>
    /// <param name="ct"></param>
    [HttpGet]
    public Task<SearchResultDto> Search([FromQuery] SearchRequest request, CancellationToken ct) => matching.SearchAsync(request, ct);
}
