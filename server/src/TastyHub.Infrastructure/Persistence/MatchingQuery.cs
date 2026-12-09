using System.Data.Common;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using TastyHub.Application.Common;

namespace TastyHub.Infrastructure.Persistence;

/// <summary>
/// Implementarea SQL a algoritmului „Ce pot găti?” (proiectarea 3.6): o singură interogare agregată pe recipe_ingredients,
/// cu COUNT(...) FILTER (WHERE ingredient_id = ANY(:H)) și main_ingredient_count precalculat.
/// </summary>
public class MatchingQuery(AppDbContext db) : IMatchingQuery
{
    private async Task<DbCommand> CommandAsync(string sql, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        return cmd;
    }

    private static void Add(DbCommand cmd, string name, object? value, NpgsqlDbType type) =>
        cmd.Parameters.Add(new NpgsqlParameter(name, type) { Value = value ?? DBNull.Value });

    public async Task<MatchPage> SearchAsync(MatchQuery q, CancellationToken ct = default)
    {
        var where = new StringBuilder();
        if (q.Text is not null)
            where.Append(" AND (immutable_unaccent(lower(r.title)) LIKE '%' || immutable_unaccent(lower(@q)) || '%'" +
                         " OR word_similarity(immutable_unaccent(lower(@q)), immutable_unaccent(lower(r.title))) >= 0.5)");
        if (q.CategoryId is not null) where.Append(" AND r.category_id = @cat");
        if (q.MaxMinutes is not null) where.Append(" AND r.prep_minutes <= @maxmin");
        if (q.Difficulties.Count > 0) where.Append(" AND r.difficulty = ANY(@diff)");
        if (q.Costs.Count > 0) where.Append(" AND r.cost_level = ANY(@cost)");
        if (q.Vegetarian)
            where.Append(" AND NOT EXISTS (SELECT 1 FROM recipe_ingredients x JOIN ingredients i ON i.id = x.ingredient_id" +
                         " WHERE x.recipe_id = r.id AND NOT x.is_optional AND i.contains_meat)");
        if (q.Fasting)
            where.Append(" AND NOT EXISTS (SELECT 1 FROM recipe_ingredients x JOIN ingredients i ON i.id = x.ingredient_id" +
                         " WHERE x.recipe_id = r.id AND NOT x.is_optional AND i.is_animal_origin)");
        if (q.ExcludeAllergens.Count > 0)
            where.Append(" AND NOT EXISTS (SELECT 1 FROM recipe_ingredients x JOIN ingredient_allergens ia ON ia.ingredient_id = x.ingredient_id" +
                         " WHERE x.recipe_id = r.id AND ia.allergen_id = ANY(@alg))");

        var order = q.Sort switch
        {
            "rating" => "avg_rating DESC, rating_count DESC, score DESC",
            "cooked" => "cooked_count DESC, avg_rating DESC, score DESC",
            "newest" => "created_at DESC",
            "time" => "prep_minutes ASC, score DESC",
            _ => "score DESC, (p - have) ASC, cooked_count DESC, avg_rating DESC"
        };

        var sql = $"""
            WITH m AS (
                SELECT ri.recipe_id,
                       COUNT(DISTINCT ri.ingredient_id) FILTER (WHERE ri.ingredient_id = ANY(@h)) AS have
                FROM recipe_ingredients ri
                WHERE NOT ri.is_optional AND ri.ingredient_id IS NOT NULL AND NOT (ri.ingredient_id = ANY(@b))
                GROUP BY ri.recipe_id
            ), scored AS (
                SELECT r.id, r.main_ingredient_count AS p, COALESCE(m.have, 0)::int AS have,
                       CASE WHEN r.main_ingredient_count = 0 THEN 1.0
                            ELSE COALESCE(m.have, 0)::float8 / r.main_ingredient_count END AS score,
                       r.cooked_count, r.avg_rating, r.rating_count, r.created_at, r.prep_minutes
                FROM recipes r LEFT JOIN m ON m.recipe_id = r.id
                WHERE r.status = 0{where}
            )
            SELECT id, p, have, score, COUNT(*) OVER () AS total
            FROM scored
            WHERE @k::int IS NULL OR (p - have) <= @k::int
            ORDER BY {order}, id
            OFFSET @off LIMIT @lim
            """;

        await using var cmd = await CommandAsync(sql, ct);
        Add(cmd, "h", q.ExpandedPantry.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        Add(cmd, "b", q.Basic.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        Add(cmd, "k", q.MaxMissing, NpgsqlDbType.Integer);
        Add(cmd, "off", q.Offset, NpgsqlDbType.Integer);
        Add(cmd, "lim", q.Limit, NpgsqlDbType.Integer);
        if (q.Text is not null) Add(cmd, "q", q.Text, NpgsqlDbType.Text);
        if (q.CategoryId is not null) Add(cmd, "cat", q.CategoryId, NpgsqlDbType.Integer);
        if (q.MaxMinutes is not null) Add(cmd, "maxmin", q.MaxMinutes, NpgsqlDbType.Integer);
        if (q.Difficulties.Count > 0) Add(cmd, "diff", q.Difficulties.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        if (q.Costs.Count > 0) Add(cmd, "cost", q.Costs.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        if (q.ExcludeAllergens.Count > 0) Add(cmd, "alg", q.ExcludeAllergens.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);

        var rows = new List<MatchRow>();
        var total = 0;
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new MatchRow(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetDouble(3)));
            total = (int)reader.GetInt64(4);
        }
        if (rows.Count == 0 && q.Offset > 0)
        {
            await reader.CloseAsync();
            // pagina cerută e după final: total-ul tot trebuie raportat
            var countQ = q with { Offset = 0, Limit = 1 };
            total = (await SearchAsync(countQ, ct)).Total;
        }
        return new MatchPage(rows, total);
    }

    public async Task<Dictionary<int, List<string>>> MissingAsync(IReadOnlyCollection<int> recipeIds, IReadOnlyCollection<int> expandedPantry,
        IReadOnlyCollection<int> basic, CancellationToken ct = default)
    {
        var result = new Dictionary<int, List<string>>();
        if (recipeIds.Count == 0) return result;
        const string sql = """
            SELECT ri.recipe_id, i.name
            FROM recipe_ingredients ri JOIN ingredients i ON i.id = ri.ingredient_id
            WHERE ri.recipe_id = ANY(@ids) AND NOT ri.is_optional
              AND NOT (ri.ingredient_id = ANY(@h)) AND NOT (ri.ingredient_id = ANY(@b))
            ORDER BY ri.recipe_id, ri.position
            """;
        await using var cmd = await CommandAsync(sql, ct);
        Add(cmd, "ids", recipeIds.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        Add(cmd, "h", expandedPantry.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        Add(cmd, "b", basic.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var id = reader.GetInt32(0);
            if (!result.TryGetValue(id, out var l)) result[id] = l = [];
            var name = reader.GetString(1);
            if (!l.Contains(name)) l.Add(name);
        }
        return result;
    }

    public async Task<List<int>> SuggestIngredientIdsAsync(string text, int take, CancellationToken ct = default)
    {
        // pg_trgm: autocompletare tolerantă la greșeli de tastare, pe numele și sinonimele normalizate.
        const string sql = """
            SELECT id FROM (
                SELECT i.id, GREATEST(similarity(i.normalized_name, @q), word_similarity(@q, i.normalized_name),
                       COALESCE(MAX(GREATEST(similarity(s.normalized_synonym, @q), word_similarity(@q, s.normalized_synonym))), 0)) AS sim,
                       (i.normalized_name LIKE @q || '%') AS prefix, length(i.name) AS len
                FROM ingredients i LEFT JOIN ingredient_synonyms s ON s.ingredient_id = i.id
                GROUP BY i.id
            ) t
            WHERE prefix OR sim >= 0.3
            ORDER BY prefix DESC, sim DESC, len
            LIMIT @take
            """;
        await using var cmd = await CommandAsync(sql, ct);
        Add(cmd, "q", text, NpgsqlDbType.Text);
        Add(cmd, "take", take, NpgsqlDbType.Integer);
        var ids = new List<int>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) ids.Add(reader.GetInt32(0));
        return ids;
    }
}
