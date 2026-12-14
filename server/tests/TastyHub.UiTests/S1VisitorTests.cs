using OpenQA.Selenium;

namespace TastyHub.UiTests;

/// <summary>S1 — Ana, vizitator fără cont, pe telefon (360px): ingrediente → rezultate → filtre → rețetă → porții → mod de gătit.</summary>
[Collection("UI")]
public class S1VisitorTests : IDisposable
{
    private readonly Browser b = new(mobile: true);
    public void Dispose() => b.Dispose();

    [Fact]
    public void S1_Vizitator_gaseste_si_gateste_o_reteta_pe_telefon()
    {
        b.Go("/");
        b.Logout();
        b.Go("/");
        b.AssertNoHorizontalScroll();

        // 1. Introduce 4 ingrediente pe pagina principală (tolerant la diacritice: „rosii”, „ceapa”).
        b.PickIngredient("home-ingredient-input", "oua", "ouă");
        b.PickIngredient("home-ingredient-input", "rosii", "roșii");
        b.PickIngredient("home-ingredient-input", "ceapa", "ceapă");
        b.PickIngredient("home-ingredient-input", "telemea", "telemea");
        b.Click("home-search");

        // 2. Rezultate ordonate după potrivire, cu ingredientele lipsă evidențiate.
        b.WaitUrl("/cauta");
        b.WaitText("[data-test='result-count']", "rețete găsite");
        b.AssertNoHorizontalScroll();
        var percents = b.All("[data-test='match-percent']").Select(e => int.Parse(e.Text.TrimEnd('%'))).ToList();
        Assert.True(percents.Count >= 3, "Ar trebui să existe mai multe rezultate");
        Assert.Equal(percents.OrderByDescending(p => p), percents);
        Assert.True(b.Exists("[data-test='missing']") || percents.All(p => p == 100));
        // Eticheta rămâne o „pastilă” mică, inclusiv cea verde de 100% (nu se întinde pe tot cardul tăind „10” din „100%”).
        foreach (var badge in b.All("[data-test='match-percent']"))
            Assert.True(badge.Size.Width < 120, $"Eticheta „{badge.Text}” are {badge.Size.Width}px lățime");

        // 3. Filtrează după timp (≤ 30 min) și dificultate (ușoară).
        b.Click("toggle-filters");
        b.Click("time-30");
        b.Click("difficulty-1");
        b.Click(b.El(".close-filters"));
        b.WaitUrl("max=30");
        b.Wait().Until(d => d.Url.Contains("dif=1"));
        b.WaitText("[data-test='result-count']", "găsit");
        var first = b.El("app-recipe-card a");
        var cardPercent = int.Parse(first.FindElement(By.CssSelector("[data-test='match-percent']")).Text.TrimEnd('%'));

        // 4. Deschide rețeta, ajustează porțiile.
        b.Click(first);
        b.WaitUrl("/reteta/");
        b.T("recipe-title");
        b.AssertNoHorizontalScroll();
        var servingsBefore = b.T("servings").Text;
        var qtyBefore = b.T("ingredient-qty").Text;
        b.Click("servings-plus");
        b.Click("servings-plus");
        b.Wait().Until(_ => b.T("servings").Text != servingsBefore);
        Assert.NotEqual(qtyBefore, b.T("ingredient-qty").Text);
        Assert.True(b.Exists("[data-test='pantry-summary']"), "Pagina rețetei arată ce ai și ce îți lipsește din cămară");
        // Același procent ca pe card: ingredientele de bază (sare, ulei...) nu se numără nici pe pagina rețetei.
        var summary = b.T("pantry-summary").Text;
        Assert.Contains(cardPercent == 100 ? "toate ingredientele principale" : $"Ai {cardPercent}%", summary);

        // 5. Mod de gătit pas cu pas.
        b.Click("start-cooking");
        b.WaitUrl("/gatire");
        b.WaitText("[data-test='cook-step-number']", "Pasul 1 din");
        b.AssertNoHorizontalScroll();
        var total = int.Parse(b.T("cook-step-number").Text.Split(' ').Last());
        for (var i = 1; i < total; i++)
        {
            b.Click("cook-next");
            b.WaitText("[data-test='cook-step-number']", $"Pasul {i + 1} din");
        }
        b.Click("cook-next");
        b.T("cook-finished");
        // Vizitatorul este invitat să se autentifice pentru „Am gătit-o!”.
        b.Click("cook-mark-cooked");
        b.WaitUrl("/autentificare");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/cauta")]
    [InlineData("/camara")]
    [InlineData("/provocari")]
    [InlineData("/autentificare")]
    [InlineData("/bucatarii-comunitatii")]
    public void Paginile_publice_se_afiseaza_corect_la_360px(string path)
    {
        b.Go(path);
        b.El("main h1");
        Thread.Sleep(400);
        b.AssertNoHorizontalScroll();
        Assert.Equal(5, b.All(".bottom-nav a").Count(e => e.Displayed));
    }
}
