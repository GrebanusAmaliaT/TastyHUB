using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TastyHub.Application.Common;
using TastyHub.Domain.Entities;

namespace TastyHub.Infrastructure.Persistence;

/// <summary>Contul ASP.NET Core Identity; partajează tabela <c>users</c> cu profilul de domeniu <see cref="User"/>.</summary>
public class AppIdentityUser : IdentityUser<int>
{
    public User Profile { get; set; } = null!;
}

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppIdentityUser, IdentityRole<int>, int>(options), IAppDbContext
{
    public DbSet<User> Members => Set<User>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<IngredientSynonym> IngredientSynonyms => Set<IngredientSynonym>();
    public DbSet<Allergen> Allergens => Set<Allergen>();
    public DbSet<IngredientAllergen> IngredientAllergens => Set<IngredientAllergen>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<RecipeStep> RecipeSteps => Set<RecipeStep>();
    public DbSet<PantryItem> PantryItems => Set<PantryItem>();
    public DbSet<CookedEntry> CookedEntries => Set<CookedEntry>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<CollectionRecipe> CollectionRecipes => Set<CollectionRecipe>();
    public DbSet<Challenge> Challenges => Set<Challenge>();
    public DbSet<ChallengeEntry> ChallengeEntries => Set<ChallengeEntry>();
    public DbSet<PointTransaction> PointTransactions => Set<PointTransaction>();
    public DbSet<Badge> Badges => Set<Badge>();
    public DbSet<UserBadge> UserBadges => Set<UserBadge>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<InfluencerApplication> InfluencerApplications => Set<InfluencerApplication>();

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default)
    {
        if (Database.CurrentTransaction is not null || !Database.IsRelational()) return new NoopTransaction();
        return new EfTransaction(await Database.BeginTransactionAsync(ct));
    }

    private sealed class EfTransaction(IDbContextTransaction tx) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => tx.CommitAsync(ct);
        public ValueTask DisposeAsync() => tx.DisposeAsync();
    }

    private sealed class NoopTransaction : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        if (Database.IsNpgsql())
        {
            b.HasPostgresExtension("unaccent");
            b.HasPostgresExtension("pg_trgm");
        }

        // ---- Identity + profil (table splitting pe „users”) ----
        b.Entity<AppIdentityUser>(e =>
        {
            e.ToTable("users");
            e.HasOne(u => u.Profile).WithOne().HasForeignKey<User>(p => p.Id);
            e.Navigation(u => u.Profile).IsRequired();
        });
        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(u => u.DisplayName).HasMaxLength(60).IsRequired();
            e.Property(u => u.SocialLink).HasMaxLength(200);
            e.HasIndex(u => u.TotalPoints);
        });
        b.Entity<IdentityRole<int>>().ToTable("roles");
        b.Entity<IdentityUserRole<int>>().ToTable("user_roles");
        b.Entity<IdentityUserClaim<int>>().ToTable("user_claims");
        b.Entity<IdentityUserLogin<int>>().ToTable("user_logins");
        b.Entity<IdentityUserToken<int>>().ToTable("user_tokens");
        b.Entity<IdentityRoleClaim<int>>().ToTable("role_claims");

        // ---- Rețete și ingrediente (Figura 5) ----
        b.Entity<Ingredient>(e =>
        {
            e.Property(i => i.Name).HasMaxLength(60).IsRequired();
            e.Property(i => i.NormalizedName).HasMaxLength(60).IsRequired();
            e.Property(i => i.Category).HasMaxLength(60);
            e.HasIndex(i => i.NormalizedName).IsUnique();
            if (Database.IsNpgsql())
                e.HasIndex(i => i.NormalizedName, "ix_ingredients_normalized_name_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
            e.HasOne(i => i.Parent).WithMany().HasForeignKey(i => i.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(i => i.Synonyms).WithOne(s => s.Ingredient).HasForeignKey(s => s.IngredientId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(i => i.Allergens).WithOne().HasForeignKey(a => a.IngredientId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<IngredientSynonym>(e =>
        {
            e.Property(s => s.Synonym).HasMaxLength(60).IsRequired();
            e.Property(s => s.NormalizedSynonym).HasMaxLength(60).IsRequired();
            e.HasIndex(s => new { s.IngredientId, s.NormalizedSynonym }).IsUnique();
            if (Database.IsNpgsql())
                e.HasIndex(s => s.NormalizedSynonym, "ix_ingredient_synonyms_normalized_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
        });
        b.Entity<Allergen>(e => { e.HasIndex(a => a.Code).IsUnique(); e.Property(a => a.Name).HasMaxLength(80); e.Property(a => a.Code).HasMaxLength(20); });
        b.Entity<IngredientAllergen>(e =>
        {
            e.HasKey(x => new { x.IngredientId, x.AllergenId });
            e.HasOne(x => x.Allergen).WithMany().HasForeignKey(x => x.AllergenId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Category>(e => { e.Property(c => c.Name).HasMaxLength(60).IsRequired(); e.HasIndex(c => c.Name).IsUnique(); });

        b.Entity<Recipe>(e =>
        {
            e.Property(r => r.Title).HasMaxLength(120).IsRequired();
            e.Property(r => r.Slug).HasMaxLength(90).IsRequired();
            e.Property(r => r.Description).HasMaxLength(1000);
            e.Property(r => r.PhotoKey).HasMaxLength(80);
            e.HasOne(r => r.Author).WithMany().HasForeignKey(r => r.AuthorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Category).WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(r => r.Ingredients).WithOne().HasForeignKey(i => i.RecipeId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.Steps).WithOne().HasForeignKey(s => s.RecipeId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(r => new { r.Status, r.CategoryId });
            e.HasIndex(r => r.AuthorId);
            e.HasIndex(r => r.CreatedAt);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_recipes_difficulty", "difficulty BETWEEN 1 AND 3");
                t.HasCheckConstraint("ck_recipes_cost", "cost_level BETWEEN 1 AND 3");
                t.HasCheckConstraint("ck_recipes_servings", "servings BETWEEN 1 AND 20");
                t.HasCheckConstraint("ck_recipes_prep", "prep_minutes BETWEEN 1 AND 600");
            });
        });
        b.Entity<RecipeIngredient>(e =>
        {
            e.Property(i => i.Quantity).HasPrecision(10, 2);
            e.Property(i => i.Unit).HasMaxLength(20).IsRequired();
            e.Property(i => i.FreeTextName).HasMaxLength(60);
            e.HasOne(i => i.Ingredient).WithMany().HasForeignKey(i => i.IngredientId).OnDelete(DeleteBehavior.Restrict);
            // Index pentru potrivire (proiectarea 6.1): (ingredient_id, recipe_id)
            e.HasIndex(i => new { i.IngredientId, i.RecipeId });
            e.HasIndex(i => i.RecipeId);
            e.ToTable(t => t.HasCheckConstraint("ck_recipe_ingredients_qty", "quantity > 0"));
        });
        b.Entity<RecipeStep>(e =>
        {
            e.Property(s => s.Text).HasMaxLength(1000).IsRequired();
            e.HasIndex(s => new { s.RecipeId, s.StepNumber }).IsUnique();
        });
        b.Entity<PantryItem>(e =>
        {
            e.HasKey(p => new { p.UserId, p.IngredientId });
            e.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Ingredient).WithMany().HasForeignKey(p => p.IngredientId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Comunitate și gamificare (Figura 6) ----
        b.Entity<CookedEntry>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.RecipeId }).IsUnique(); // un singur „Am gătit-o” per rețetă
            e.HasIndex(c => new { c.RecipeId, c.CreatedAt });
            e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Recipe).WithMany().HasForeignKey(c => c.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Review>(e =>
        {
            e.Property(r => r.Comment).HasMaxLength(1000);
            e.HasIndex(r => new { r.UserId, r.RecipeId }).IsUnique();
            e.HasIndex(r => r.RecipeId);
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Recipe).WithMany().HasForeignKey(r => r.RecipeId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("ck_reviews_stars", "stars BETWEEN 1 AND 5"));
        });
        b.Entity<Collection>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(60).IsRequired();
            e.HasIndex(c => c.UserId);
            e.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(c => c.Recipes).WithOne().HasForeignKey(r => r.CollectionId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<CollectionRecipe>(e =>
        {
            e.HasKey(c => new { c.CollectionId, c.RecipeId });
            e.HasOne(c => c.Recipe).WithMany().HasForeignKey(c => c.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Challenge>(e =>
        {
            e.Property(c => c.Title).HasMaxLength(100).IsRequired();
            e.Property(c => c.Description).HasMaxLength(1000);
            e.Property(c => c.RuleValue).HasMaxLength(20);
            e.HasOne(c => c.Influencer).WithMany().HasForeignKey(c => c.InfluencerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.WinnerRecipe).WithMany().HasForeignKey(c => c.WinnerRecipeId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(c => c.Entries).WithOne(x => x.Challenge).HasForeignKey(x => x.ChallengeId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(c => new { c.Status, c.StartsAt, c.EndsAt });
        });
        b.Entity<ChallengeEntry>(e =>
        {
            e.HasIndex(x => new { x.ChallengeId, x.UserId }).IsUnique(); // o rețetă per utilizator per provocare
            e.HasIndex(x => x.RecipeId);
            e.HasOne(x => x.Recipe).WithMany().HasForeignKey(x => x.RecipeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<PointTransaction>(e =>
        {
            e.Property(t => t.Description).HasMaxLength(200);
            e.HasIndex(t => new { t.UserId, t.CreatedAt });
            e.HasIndex(t => new { t.UserId, t.Reason, t.SourceUserId, t.CreatedAt });
            e.HasIndex(t => new { t.RecipeId, t.Reason });
            e.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Badge>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(60);
            e.Property(x => x.Description).HasMaxLength(200);
            e.HasIndex(x => x.Code).IsUnique();
        });
        b.Entity<UserBadge>(e =>
        {
            e.HasKey(x => new { x.UserId, x.BadgeId }); // UNIQUE (user_id, badge_id)
            e.Property(x => x.Note).HasMaxLength(120);
            e.HasOne(x => x.Badge).WithMany().HasForeignKey(x => x.BadgeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Notification>(e =>
        {
            e.Property(n => n.Type).HasMaxLength(30);
            e.Property(n => n.Message).HasMaxLength(400);
            e.Property(n => n.Link).HasMaxLength(200);
            e.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });
            e.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Administrare (6.3) ----
        b.Entity<Report>(e =>
        {
            e.Property(r => r.Reason).HasMaxLength(300);
            e.HasIndex(r => new { r.ReporterId, r.TargetType, r.TargetId }).IsUnique();
            e.HasIndex(r => new { r.TargetType, r.TargetId, r.Status });
            e.HasOne(r => r.Reporter).WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<InfluencerApplication>(e =>
        {
            e.Property(a => a.SocialLinks).HasMaxLength(500);
            e.Property(a => a.Motivation).HasMaxLength(1000);
            e.HasIndex(a => new { a.UserId, a.Status });
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Toate datele calendaristice în UTC (timestamptz).
    }
}
