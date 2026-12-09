using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TastyHub.Application.Common;

namespace TastyHub.Api.Infrastructure;

public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
    public bool IsInRole(string role) => Principal?.IsInRole(role) == true;
}

/// <summary>Rulează validatorii FluentValidation pentru argumentele acțiunilor (validarea pe server, mesaje în română lângă câmp).</summary>
public class FluentValidationFilter(IServiceProvider sp) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var arg in context.ActionArguments.Values)
        {
            if (arg is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(arg.GetType());
            if (sp.GetService(validatorType) is not IValidator validator) continue;
            var result = await validator.ValidateAsync(new ValidationContext<object>(arg));
            if (result.IsValid) continue;
            var errors = result.Errors.GroupBy(e => CamelPath(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            context.Result = new BadRequestObjectResult(new ValidationProblemDetails(errors)
            {
                Title = result.Errors[0].ErrorMessage, Status = 400
            });
            return;
        }
        await next();
    }

    public static string CamelPath(string path) =>
        string.Join('.', path.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
}

/// <summary>Transformă excepțiile în răspunsuri ProblemDetails cu mesaje în limba română.</summary>
public class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (AppException ex) { await WriteAsync(ctx, ex.StatusCode, ex.Message, ex.Errors); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        { await WriteAsync(ctx, 409, "Acțiunea a fost deja înregistrată.", null); }
        catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Eroare neașteptată la {Path}", ctx.Request.Path);
            await WriteAsync(ctx, 500, "A apărut o eroare neașteptată. Încearcă din nou.", null);
        }
    }

    private static async Task WriteAsync(HttpContext ctx, int status, string title, IDictionary<string, string[]>? errors)
    {
        if (ctx.Response.HasStarted) return;
        ctx.Response.Clear();
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/problem+json";
        object pd = errors is null
            ? new ProblemDetails { Title = title, Status = status }
            : new ValidationProblemDetails(errors.ToDictionary(k => FluentValidationFilter.CamelPath(k.Key), v => v.Value)) { Title = title, Status = status };
        await ctx.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(pd, pd.GetType(),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
    }
}
