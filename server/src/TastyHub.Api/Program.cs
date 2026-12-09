using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using TastyHub.Api.Infrastructure;
using TastyHub.Application;
using TastyHub.Application.Common;
using TastyHub.Infrastructure;
using TastyHub.Infrastructure.Identity;
using TastyHub.Infrastructure.Persistence;
using TastyHub.Infrastructure.Seed;
using TastyHub.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// ---------- Autentificare JWT; rolurile sunt verificate pe server la fiecare endpoint ----------
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Configurați Jwt:Key (cel puțin 32 de caractere).");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = true;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwt.Issuer, ValidateAudience = true, ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
        RoleClaimType = System.Security.Claims.ClaimTypes.Role, NameClaimType = "name"
    };
    o.Events = new JwtBearerEvents
    {
        // Conturile suspendate, șterse sau cu rolurile schimbate (security stamp nou) nu mai pot folosi token-ul vechi.
        OnTokenValidated = async ctx =>
        {
            var um = ctx.HttpContext.RequestServices.GetRequiredService<UserManager<AppIdentityUser>>();
            var id = ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var user = id is null ? null : await um.FindByIdAsync(id);
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var profile = user is null ? null : await db.Members.FindAsync(user.Id);
            if (user is null || profile is null || profile.IsSuspended || profile.DeletedAt is not null
                || user.SecurityStamp != ctx.Principal!.FindFirst("stamp")?.Value)
                ctx.Fail("Sesiunea nu mai este validă. Conectează-te din nou.");
        }
    };
});
builder.Services.AddAuthorization();

builder.Services.AddControllers(o =>
    {
        o.Filters.Add<FluentValidationFilter>();
        o.Filters.Add(new Microsoft.AspNetCore.Mvc.ProducesAttribute("application/json"));
    })
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
    {
        var errors = ctx.ModelState.Where(kv => kv.Value?.Errors.Count > 0)
            .ToDictionary(kv => FluentValidationFilter.CamelPath(kv.Key.TrimStart('$', '.')),
                kv => kv.Value!.Errors.Select(e => "Valoare invalidă.").Distinct().ToArray());
        return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new Microsoft.AspNetCore.Mvc.ValidationProblemDetails(errors)
            { Title = "Datele trimise nu sunt valide.", Status = 400 });
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "TastyHUB API", Version = "v1", Description = "API REST TastyHUB — Echipa 17, Ingineria Programării 2026" });
    var xml = Path.Combine(AppContext.BaseDirectory, "TastyHub.Api.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT", In = ParameterLocation.Header,
        Description = "Token-ul JWT primit la /api/auth/login"
    });
    c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", doc)] = [] });
    c.CustomSchemaIds(SchemaId);
    c.SupportNonNullableReferenceTypes();
    c.NonNullableReferenceTypesAsRequired();
});

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:4200"])
    .AllowAnyHeader().AllowAnyMethod()));

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear(); o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseSwagger();
app.UseSwaggerUI(c => { c.SwaggerEndpoint("/swagger/v1/swagger.json", "TastyHUB API v1"); c.DocumentTitle = "TastyHUB API"; });

// Fotografiile rețetelor (volumul „images”), servite la /images/{photo_key}.
var imgOptions = app.Services.GetRequiredService<IOptions<ImageStorageOptions>>().Value;
var imgPath = Path.GetFullPath(imgOptions.Path);
Directory.CreateDirectory(imgPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imgPath), RequestPath = imgOptions.UrlPrefix,
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "public,max-age=604800"
});

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

if (app.Configuration.GetValue("Seed:Enabled", true))
    await app.Services.GetRequiredService<DataSeeder>().SeedAsync();

app.Run();

static string SchemaId(Type t) => t.IsGenericType
    ? t.Name[..t.Name.IndexOf('`')] + "Of" + string.Concat(t.GetGenericArguments().Select(SchemaId))
    : t.Name;

public partial class Program;
