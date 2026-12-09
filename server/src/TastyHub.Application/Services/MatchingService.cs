using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

/// <summary>
/// Algoritmul „Ce pot găti?” (proiectarea 3.6 + diagrama de secvențe 8.1): extinde cămara cu strămoșii din ierarhie
/// și cu ingredientele de bază, execută o singură interogare agregată și, dacă rezultatul e gol, repetă interogarea fără prag
/// și întoarce primele 10 rețete marcate „cele mai apropiate”.
/// </summary>
public class MatchingService(IAppDbContext db, IMatchingQuery query, IngredientGraph graph, CardMapper mapper)
{
    public static readonly string[] Sorts = ["match", "rating", "cooked", "newest", "time"];

    public async Task<SearchResultDto> SearchAsync(SearchRequest req, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var have = req.Ingredients.Distinct().ToList();
        var hasIngredients = have.Count > 0;
        var k = Matching.ClampK(req.K);
        var sort = Sorts.Contains(req.Sort) ? req.Sort! : (hasIngredients ? "match" : "cooked");
        if (!hasIngredients && sort == "match") sort = "cooked";
        var page = Math.Max(1, req.Page);
        var basic = await graph.BasicAsync(ct);
        var expanded = hasIngredients ? await graph.ExpandAsync(have, ct) : [];

        MatchQuery Build(int? maxMissing, string s, int offset, int limit) => new(
            expanded, basic, hasIngredients, maxMissing, string.IsNullOrWhiteSpace(req.Q) ? null : req.Q.Trim(), req.CategoryId,
            req.MaxMinutes, req.Difficulty.Where(d => d is >= 1 and <= 3).ToList(), req.Cost.Where(c => c is >= 1 and <= 3).ToList(),
            req.Vegetarian, req.Fasting, req.ExcludeAllergens, s, offset, limit);

        var result = await query.SearchAsync(Build(hasIngredients ? k : null, sort, (page - 1) * Matching.PageSize, Matching.PageSize), ct);
        var closest = false;
        if (hasIngredients && result.Total == 0)
        {
            // Tactica anti-listă-goală (3.5): cele mai apropiate 10 rețete, după scor.
            result = await query.SearchAsync(Build(null, "match", 0, Matching.FallbackCount), ct);
            result = result with { Total = result.Rows.Count };
            closest = true;
            page = 1;
        }

        var ids = result.Rows.Select(r => r.RecipeId).ToList();
        var cards = await CardMapper.Project(db.Recipes.Where(r => ids.Contains(r.Id))).ToListAsync(ct);
        var byId = cards.ToDictionary(c => c.Id);
        var missing = hasIngredients ? await query.MissingAsync(ids, expanded, basic, ct) : new Dictionary<int, List<string>>();
        var items = result.Rows.Where(r => byId.ContainsKey(r.RecipeId)).Select(r => mapper.Card(byId[r.RecipeId],
            hasIngredients ? (int)Math.Round(r.Score * 100) : null,
            hasIngredients ? (missing.TryGetValue(r.RecipeId, out var m) ? m.ToArray() : []) : null)).ToList();

        return new SearchResultDto(items, result.Total, page, Matching.PageSize, closest, k, sw.ElapsedMilliseconds);
    }
}
