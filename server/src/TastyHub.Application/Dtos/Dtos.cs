namespace TastyHub.Application.Dtos;

// ---------- Dicționar ----------
public record IngredientDto(int Id, string Name, string Category, int? ParentId, bool IsBasic, bool IsAnimalOrigin, bool ContainsMeat,
    string[] Synonyms, int[] AllergenIds);
public record CategoryDto(int Id, string Name);
public record AllergenDto(int Id, string Code, string Name);
public record MetaDto(string[] Units, CategoryDto[] Categories, AllergenDto[] Allergens, LevelDto[] Levels, int[] BasicIngredientIds,
    OptionDto[] Difficulties, OptionDto[] Costs, int AntiWasteMinPercent, int[] PopularIngredientIds, int PublicCollectionsMinLevel, int ThemeProposalMinLevel);
public record OptionDto(int Value, string Label);
public record LevelDto(int Index, string Name, int Threshold, string Unlocks);

// ---------- Utilizatori ----------
public record UserSummaryDto(int Id, string DisplayName, int Level, string LevelName, bool IsInfluencer, string? SocialLink, bool IsDeleted);

// ---------- Rețete ----------
public record RecipeCardDto(
    int Id, string Slug, string Title, string? PhotoUrl, int CategoryId, string CategoryName,
    int PrepMinutes, int Difficulty, int CostLevel, int Servings, int CookedCount, double AvgRating, int RatingCount,
    UserSummaryDto Author, DateTime CreatedAt,
    int? MatchPercent = null, string[]? Missing = null, int? MissingCount = null);

public record RecipeIngredientDto(int Id, int? IngredientId, string Name, decimal Quantity, string Unit, bool IsOptional, bool IsBasic, bool IsFreeText);
public record RecipeStepDto(int Number, string Text);

public record RecipeDetailDto(
    int Id, string Slug, string Title, string Description, string? PhotoUrl, int CategoryId, string CategoryName,
    int PrepMinutes, int Difficulty, int CostLevel, int Servings, int CookedCount, double AvgRating, int RatingCount,
    string Status, DateTime CreatedAt, UserSummaryDto Author,
    List<RecipeIngredientDto> Ingredients, List<RecipeStepDto> Steps,
    bool IsVegetarian, bool IsFasting, string[] Allergens,
    bool CanEdit, bool HasCooked, ReviewDto? MyReview, int[] MyCollectionIds);

public record RecipeIngredientInput(int? IngredientId, string? FreeTextName, decimal Quantity, string Unit, bool IsOptional);

public record RecipeInput(
    string Title, int CategoryId, int PrepMinutes, int Difficulty, int CostLevel, int Servings, string? Description,
    List<RecipeIngredientInput> Ingredients, List<string> Steps, bool RightsConfirmed);

public record ReviewDto(int Id, int Stars, string? Comment, DateTime CreatedAt, UserSummaryDto User, bool AuthorCooked, bool IsMine);
public record ReviewInput(int Stars, string? Comment);

public record CookInput(bool FromPantry);
public record CookResultDto(int PointsEarned, bool AntiWaste, int MatchPercent, string[] NewBadges, string? NewLevel, string Message);

// ---------- Căutare ----------
public record SearchRequest
{
    public List<int> Ingredients { get; init; } = [];
    public int? K { get; init; }
    public string? Q { get; init; }
    public int? CategoryId { get; init; }
    public int? MaxMinutes { get; init; }
    public List<int> Difficulty { get; init; } = [];
    public List<int> Cost { get; init; } = [];
    public bool Vegetarian { get; init; }
    public bool Fasting { get; init; }
    public List<int> ExcludeAllergens { get; init; } = [];
    public string? Sort { get; init; }
    public int Page { get; init; } = 1;
}

public record SearchResultDto(List<RecipeCardDto> Items, int Total, int Page, int PageSize, bool Closest, int K, long ElapsedMs);

// ---------- Cămară ----------
public record PantryDto(List<IngredientDto> Items, List<IngredientDto> Basic);
public record PantryUpdate(List<int> IngredientIds);

// ---------- Gamificare / profil ----------
public record BadgeStatusDto(string Code, string Name, string Description, bool Earned, DateTime? AwardedAt, string? Note);
public record PointTransactionDto(int Id, int Amount, string Reason, string Description, int? RecipeId, DateTime CreatedAt);

public record ProfileDto(
    int Id, string DisplayName, string Email, string[] Roles, bool SimpleMode, string? SocialLink,
    int TotalPoints, int Level, string LevelName, int? NextThreshold, string? NextLevelName, double Progress,
    int AntiWasteCount, int CookedCount, List<BadgeStatusDto> Badges, List<RecipeCardDto> MyRecipes,
    InfluencerApplicationDto? InfluencerApplication, bool CanApplyInfluencer, bool CanProposeTheme, bool CanMakePublicCollections);

public record PublicProfileDto(UserSummaryDto User, int TotalPoints, List<BadgeStatusDto> Badges, List<RecipeCardDto> Recipes,
    List<CollectionDto> PublicCollections, int CookedCount);

public record ProfileUpdate(string DisplayName, string? SocialLink, bool SimpleMode);

public record InfluencerApplicationInput(string SocialLinks, int? Followers, string Motivation);
public record InfluencerApplicationDto(int Id, UserSummaryDto User, string SocialLinks, int? Followers, string Motivation, string Status,
    DateTime CreatedAt, DateTime? DecidedAt, int UserPoints);

// ---------- Notificări ----------
public record NotificationDto(int Id, string Type, string Message, string? Link, bool IsRead, DateTime CreatedAt);

// ---------- Colecții ----------
public record CollectionDto(int Id, string Name, bool IsPublic, int RecipeCount, string? CoverPhotoUrl, int OwnerId, string OwnerName);
public record CollectionDetailDto(int Id, string Name, bool IsPublic, int OwnerId, string OwnerName, bool IsMine, List<RecipeCardDto> Recipes);
public record CollectionInput(string Name, bool IsPublic);

// ---------- Provocări ----------
public record ChallengeDto(
    int Id, string Title, string Description, string RuleType, string? RuleValue, string RuleText,
    DateTime StartsAt, DateTime EndsAt, string Phase, string PhaseLabel, UserSummaryDto Influencer,
    int Participants, int TotalCooked, RecipeCardDto? Winner, bool IsMine);

public record ChallengeEntryDto(int Id, int Rank, RecipeCardDto Recipe, UserSummaryDto User, int CookedInChallenge,
    bool IsFinalist, int? Place, bool IsMine);

public record ChallengeDetailDto(ChallengeDto Challenge, List<ChallengeEntryDto> Ranking, int[] Prizes, bool MyEntered, bool CanManage);
public record ChallengeInput(string Title, string? Description, string RuleType, string? RuleValue, DateTime? StartsAt, DateTime? EndsAt, int? DurationDays);
public record EnterChallengeInput(int RecipeId);
public record EligibleRecipeDto(RecipeCardDto Recipe, bool Eligible, string? Reason);
public record PodiumInput(List<int> EntryIds);
public record ThemeProposalInput(int InfluencerId, string Theme);

// ---------- Acasă ----------
public record HomeDto(ChallengeDto? ActiveChallenge, RecipeCardDto? WeeklyRecipe, string? WeeklyRecipeChallenge, int RecipeCount,
    int IngredientCount, int CookedTotal, List<RecipeCardDto> Popular);

// ---------- Raportări / administrare ----------
public record ReportInput(string TargetType, int TargetId, string Reason);
public record ReportGroupDto(string TargetType, int TargetId, string TargetTitle, string? TargetText, string? TargetLink,
    string TargetStatus, int ReportCount, string[] Reasons, string[] Reporters, DateTime FirstReportedAt, string Status);
public record ResolveReportInput(string Action);

public record AdminUserDto(int Id, string DisplayName, string Email, string[] Roles, int TotalPoints, string LevelName,
    bool IsSuspended, bool IsDeleted, DateTime CreatedAt, int RecipeCount);
public record RolesInput(bool Influencer, bool Admin);

public record AdminIngredientInput(string Name, string Category, int? ParentId, bool IsBasic, bool IsAnimalOrigin, bool ContainsMeat,
    List<string> Synonyms, List<int> AllergenIds);
public record FreeTextIngredientDto(string Name, int Occurrences, int[] RecipeIds);
public record MapFreeTextInput(string FreeTextName, int IngredientId);
public record CategoryInput(string Name);
public record AdminStatsDto(int Users, int Recipes, int HiddenRecipes, int PendingReports, int PendingApplications, int CookedTotal, int FreeTextPending);

public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);
