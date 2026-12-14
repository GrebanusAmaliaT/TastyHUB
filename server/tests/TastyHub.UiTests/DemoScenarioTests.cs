using OpenQA.Selenium;

namespace TastyHub.UiTests;

/// <summary>
/// Scenariile S2–S4 + Modul simplu, rulate în ordine pe datele de demo proaspete (scripts/ui-tests.sh resetează baza).
/// Rețeta publicată de Ioana în S3 este folosită apoi în S4.
/// </summary>
[Collection("UI")]
[TestCaseOrderer("TastyHub.UiTests.AlphabeticalOrderer", "TastyHub.UiTests")]
public class DemoScenarioTests : IDisposable
{
    public const string IoanaRecipe = "Paste cu dovlecei și usturoi";
    public const string ChallengeTitle = "Cină în mai puțin de 30 de minute";
    private readonly Browser b = new();
    public void Dispose() => b.Dispose();

    private void SelectOption(string selectTest, string optionCss)
    {
        b.Click(selectTest);
        b.Click(b.El(optionCss));
        b.Wait().Until(_ => !b.Exists(".cdk-overlay-pane mat-option"));
    }

    private void OpenRecipeCardByTitle(string title)
    {
        var card = b.Wait().Until(d => d.FindElements(By.CssSelector("app-recipe-card a")).FirstOrDefault(a => a.Text.Contains(title)));
        b.Click(card!);
        b.WaitText("[data-test='recipe-title']", title);
    }

    private void ClickTab(string text) =>
        b.Click(b.Wait().Until(d => d.FindElements(By.CssSelector(".mat-mdc-tab")).FirstOrDefault(t => t.Displayed && t.Text.Contains(text)))!);

    private void CloseRewardDialog() { b.Click("reward-close"); b.Wait().Until(_ => !b.Exists("[data-test='reward-dialog']")); }

    [Fact]
    public void S2a_Inregistrare_muta_camara_temporara_in_cont()
    {
        b.Go("/");
        b.Logout();
        b.Go("/camara");
        b.T("visitor-pantry");
        b.PickIngredient("pantry-input", "cartofi", "cartofi");
        b.PickIngredient("pantry-input", "smantana", "smântână");
        b.Go("/autentificare?tab=inregistrare");
        // Validarea pe client, cu mesaje în română lângă câmpuri.
        b.Click("register-submit");
        b.WaitText("mat-error", "Numele afișat este obligatoriu.");
        b.WaitText(".field-error", "Trebuie să fii de acord cu prelucrarea datelor personale");
        b.Type("register-name", "Ana Test");
        b.Type("register-email", $"ana.{DateTime.Now:HHmmssfff}@exemplu.ro");
        b.Type("register-password", "parola");
        b.Click("register-submit");
        b.WaitText("mat-error", "cel puțin 8 caractere");
        b.Type("register-password", "parola2026");
        b.Check("register-gdpr");
        b.Click("register-submit");
        b.Wait().Until(d => !d.Url.Contains("/autentificare"));
        b.Go("/camara");
        b.Wait().Until(_ => b.All("[data-test='pantry-item']").Count == 2);
        Assert.False(b.Exists("[data-test='visitor-pantry']"));
    }

    [Fact]
    public void S2b_Mihai_gateste_din_camara_si_primeste_insigna_anti_risipa_apoi_Modul_simplu()
    {
        b.Login("mihai");
        // Cămara salvată în cont → „Ce pot găti cu ce am?”.
        b.Go("/camara");
        b.Wait().Until(_ => b.All("[data-test='pantry-item']").Count > 10);
        b.Click("pantry-search");
        b.WaitUrl("/cauta");
        b.WaitText("[data-test='result-count']", "găsit");
        OpenRecipeCardByTitle("Papară cu brânză");
        b.WaitText("[data-test='pantry-summary']", "toate ingredientele principale");

        // „Am gătit-o!” din cămară → puncte anti-risipă + a 5-a gătire anti-risipă → insigna Anti-risipă bronz.
        b.Click("mark-cooked");
        Assert.True(b.T("from-pantry").FindElement(By.CssSelector("input")).Selected, "Bifat implicit când potrivirea ≥ 70%");
        b.Click("cook-confirm");
        b.WaitText("[data-test='reward-dialog']", "anti-risipă");
        b.WaitText("[data-test='reward-badge']", "Anti-risipă bronz");
        Assert.Contains("+", b.T("reward-points").Text);
        CloseRewardDialog();
        b.T("cooked-done");

        // Profilul: contorul anti-risipă = 5 și insigna câștigată.
        b.Go("/profil");
        b.WaitText("[data-test='anti-waste-count']", "5");
        Assert.Equal("true", b.T("badge-ANTIRISIPA_BRONZ").GetAttribute("data-earned"));

        // Modul simplu: punctele, insignele, nivelurile și provocările dispar; căutarea și cămara funcționează la fel.
        ClickTab("Setări");
        b.Click(b.El("[data-test='simple-mode-toggle'] button"));
        b.Wait().Until(_ => !b.Exists("[data-test='total-points']"));
        Assert.False(b.Exists("[data-test='anti-waste-count']"));
        Assert.False(b.Exists("[data-test='nav-challenges']"));
        b.Go("/");
        b.T("home-search", 10);
        Assert.False(b.Exists("[data-test='home-challenge']"));
        b.Go("/cauta");
        b.WaitText("[data-test='result-count']", "găsit");
        Assert.True(b.Exists("[data-test='match-percent']"));
        b.Go("/reteta/1");
        b.T("start-cooking");
        b.Click("start-cooking");
        b.WaitText("[data-test='cook-step-number']", "Pasul 1");

        // Revine la modul complet (pentru restul demo-ului).
        b.Go("/profil");
        ClickTab("Setări");
        b.Click(b.El("[data-test='simple-mode-toggle'] button"));
        b.Wait().Until(_ => b.Exists("[data-test='total-points']"));
    }

    [Fact]
    public void S3a_Ioana_publica_o_reteta_cu_poza_in_4_pasi()
    {
        b.Login("ioana");
        b.Go("/publica");
        if (b.Exists("[data-test='draft-discard']")) b.Click("draft-discard");

        // Pasul 1 — validare pe client (mesajele serverului, în română).
        b.Click("step1-next");
        b.WaitText("mat-error", "Titlul este obligatoriu.");
        b.Type("recipe-title", IoanaRecipe);
        b.Type("recipe-description", "Paste rapide de vară, cu dovlecei rumeniți în ulei și usturoi.");
        b.Click(b.El("[data-test='recipe-category']"));
        var paste = b.Wait().Until(d => d.FindElements(By.CssSelector("mat-option")).FirstOrDefault(o => o.Text.Contains("Paste, orez")));
        b.Click(paste!);
        b.Type("recipe-minutes", "25");
        b.Type("recipe-servings", "2");
        b.Click(b.El("[data-test='recipe-difficulty'] mat-button-toggle:first-child button"));
        b.Click(b.El("[data-test='recipe-cost'] mat-button-toggle:first-child button"));
        b.Click("step1-next");

        // Pasul 2 — ingrediente (cu autocompletare) + unul opțional.
        b.PickIngredient("publish-ingredient-input", "paste", "paste");
        b.PickIngredient("publish-ingredient-input", "dovlecei", "dovlecei");
        b.PickIngredient("publish-ingredient-input", "usturoi", "usturoi");
        b.PickIngredient("publish-ingredient-input", "parmezan", "parmezan");
        b.Type("ingredient-qty-0", "200");
        b.Type("ingredient-qty-1", "300");
        b.Type("ingredient-qty-2", "2");
        SelectOption("ingredient-unit-2", "mat-option[data-test='unit-cățel']");
        b.Type("ingredient-qty-3", "30");
        b.Click(b.El("[data-test='ingredient-optional-3'] button"));
        b.Click("step2-next");

        // Pasul 3 — pașii.
        b.Type("step-text-0", "Fierbe pastele în apă cu sare, conform instrucțiunilor de pe ambalaj.");
        b.Click("step-add");
        b.Type("step-text-1", "Taie dovleceii rondele și călește-i în ulei cu usturoiul pisat, 8 minute.");
        b.Click("step-add");
        b.Type("step-text-2", "Amestecă pastele cu dovleceii, presară parmezan și servește imediat.");
        b.Click("step3-next");

        // Pasul 4 — fotografie (JPEG verificat după conținut) + confirmarea drepturilor.
        var photo = Path.Combine(AppContext.BaseDirectory, "assets", "paste-dovlecei.jpg");
        b.Driver.FindElement(By.CssSelector("[data-test='photo-input']")).SendKeys(photo);
        b.T("photo-preview");
        b.WaitText("[data-test='photo-points-hint']", "Rețetele cu fotografie aduc mai multe puncte");
        b.Click("publish-submit");
        b.WaitText(".field-error, mat-error", "Confirmă că ești autorul rețetei");
        b.Check("rights-checkbox");
        b.Click("publish-submit");

        // Rețeta apare imediat, fără aprobare, cu fotografia.
        b.WaitUrl("/reteta/");
        b.WaitText("[data-test='recipe-title']", IoanaRecipe);
        Assert.True(b.Exists(".photo img"), "Fotografia este afișată");
        b.Go("/cauta?q=dovlecei");
        b.Wait().Until(d => d.FindElements(By.CssSelector("app-recipe-card")).Any(c => c.Text.Contains(IoanaRecipe)));
    }

    [Fact]
    public void S3b_Mihai_gaseste_gateste_si_evalueaza_reteta_Ioanei()
    {
        b.Login("mihai");
        b.Go("/cauta?q=" + Uri.EscapeDataString("Paste cu dovlecei"));
        OpenRecipeCardByTitle(IoanaRecipe);
        b.Click("mark-cooked");
        b.Click("cook-confirm");
        b.T("reward-dialog");
        CloseRewardDialog();
        b.Click("star-5");
        b.Type("review-comment", "Mi-a ieșit perfect din prima, gata în 25 de minute. Recomand!");
        b.Click("review-submit");
        b.WaitText("[data-test='review-submit']", "Actualizează");
    }

    [Fact]
    public void S3c_Ioana_primeste_notificare_puncte_nivel_si_insigna()
    {
        b.Login("ioana");
        b.Go("/");
        b.Wait().Until(_ => b.El("[data-test='nav-bell'] .mat-badge-content", 20).Text.Trim().Length > 0);
        b.Click("nav-bell");
        b.WaitUrl("/notificari");
        b.WaitText("app-notifications, main", "Mihai Popescu");
        b.WaitText("main", "Prima rețetă validată");
        b.WaitText("main", "Bucătar");
        b.Go("/profil");
        b.WaitText("[data-test='level-name']", "Bucătar");
        Assert.Equal("true", b.T("badge-PRIMA_RETETA_VALIDATA").GetAttribute("data-earned"));
        Assert.True(int.Parse(new string(b.T("total-points").Text.Where(char.IsDigit).ToArray())) >= 155);
    }

    [Fact]
    public void S4a_Radu_creeaza_o_provocare_noua()
    {
        b.Login("radu");
        b.Go("/panou-influencer");
        ClickTab("Provocare nouă");
        b.Click("cf-submit");
        b.WaitText("mat-error, .field-error", "Tema provocării este obligatorie.");
        b.Type("cf-title", "Mic dejun de weekend în 20 de minute");
        b.Type("cf-description", "Arată-ne micul dejun preferat, gata în cel mult 20 de minute.");
        SelectOption("cf-rule-type", "mat-option[data-test='cf-rule-MaxMinutes']");
        b.Type("cf-rule-value", "20");
        b.Type("cf-duration", "7");
        b.Click("cf-submit");
        b.WaitText("[data-test='my-challenges']", "Mic dejun de weekend");
    }

    [Fact]
    public void S4b_Ioana_inscrie_reteta_eligibilitatea_se_verifica_automat()
    {
        b.Login("ioana");
        b.Go("/provocari");
        var card = b.Wait().Until(d => d.FindElements(By.CssSelector("app-challenge-card a, [data-test^='challenge-card-']")).FirstOrDefault(c => c.Text.Contains(ChallengeTitle)));
        b.Click(card!);
        b.WaitText("[data-test='challenge-title']", ChallengeTitle);
        b.Click("challenge-enter");
        // Musaca (45 de minute) nu respectă regula „cel mult 30 de minute” → mesaj clar.
        var musaca = b.Wait().Until(d => d.FindElements(By.CssSelector("mat-radio-button")).FirstOrDefault(r => r.Text.Contains("Musaca")));
        b.Js("arguments[0].click();", musaca!.FindElement(By.CssSelector("input")));
        b.Click("entry-submit");
        b.WaitText("[data-test='entry-error']", "45 de minute");
        var paste = b.All("mat-radio-button").First(r => r.Text.Contains(IoanaRecipe));
        b.Js("arguments[0].click();", paste.FindElement(By.CssSelector("input")));
        b.Click("entry-submit");
        b.T("challenge-entered");
        b.WaitText("[data-test='challenge-ranking']", IoanaRecipe);
    }

    [Fact]
    public void S4c_Clasamentul_se_actualizeaza_la_Am_gatit_o()
    {
        b.Login("elena");
        b.Go("/provocari");
        var card = b.Wait().Until(d => d.FindElements(By.CssSelector("[data-test^='challenge-card-']")).FirstOrDefault(c => c.Text.Contains(ChallengeTitle)));
        b.Click(card!);
        var row = b.Wait().Until(d => d.FindElements(By.CssSelector("[data-test^='ranking-row-']")).FirstOrDefault(r => r.Text.Contains(IoanaRecipe)));
        var recipeId = row!.GetAttribute("data-test")!.Replace("ranking-row-", "");
        var before = int.Parse(new string(b.T("ranking-count-" + recipeId).Text.Where(char.IsDigit).ToArray()));
        var challengeUrl = b.Driver.Url;

        b.Go("/reteta/" + recipeId);
        b.Click("mark-cooked");
        b.Click("cook-confirm");
        b.T("reward-dialog");
        CloseRewardDialog();

        b.Driver.Navigate().GoToUrl(challengeUrl);
        b.Wait().Until(_ => int.Parse(new string(b.T("ranking-count-" + recipeId).Text.Where(char.IsDigit).ToArray())) == before + 1);
    }

    [Fact]
    public void S4d_Radu_inchide_provocarea_alege_podiumul_si_apare_Reteta_saptamanii()
    {
        b.Login("radu");
        b.Go("/provocari");
        var card = b.Wait().Until(d => d.FindElements(By.CssSelector("[data-test^='challenge-card-']")).FirstOrDefault(c => c.Text.Contains(ChallengeTitle)));
        b.Click(card!);
        b.Click("challenge-close-now");
        b.Click("confirm-ok");
        b.WaitUrl("jurizare=");
        b.T("finalists");
        // Locul 1 = primul finalist (cele mai multe gătiri), locurile 2 și 3 următorii.
        string winner = "";
        for (var p = 1; p <= 3; p++)
        {
            b.Click("podium-place-" + p);
            var opt = b.Wait().Until(d => d.FindElements(By.CssSelector(".cdk-overlay-pane mat-option")).FirstOrDefault(o => o.Enabled && o.GetAttribute("aria-disabled") != "true" && o.GetAttribute("data-test") != null));
            if (p == 1) winner = System.Text.RegularExpressions.Regex.Replace(opt!.Text.Split('(')[0], @"^\s*\d+\.\s*", "").Trim();
            b.Click(opt!);
            b.Wait().Until(_ => !b.Exists(".cdk-overlay-pane mat-option"));
        }
        b.Click("podium-confirm");
        b.Click("confirm-ok");
        b.T("podium-confirmed");

        b.Go("/");
        b.WaitText("[data-test='home-weekly']", ChallengeTitle);
        b.WaitText("[data-test='home-weekly']", winner);
    }
}
