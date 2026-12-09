using System.Collections.ObjectModel;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Chromium;
using OpenQA.Selenium.Support.UI;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace TastyHub.UiTests;

/// <summary>
/// Browser Chrome (headless implicit; HEADLESS=0 pentru fereastră vizibilă) pe aplicația pornită
/// la TASTYHUB_URL (implicit http://localhost:4200). Testele presupun datele de demo proaspete (scripts/ui-tests.sh).
/// </summary>
public sealed class Browser : IDisposable
{
    public static string BaseUrl => (Environment.GetEnvironmentVariable("TASTYHUB_URL") ?? "http://localhost:4200").TrimEnd('/');
    public const string Password = "TastyHub2026";
    public IWebDriver Driver { get; }
    public bool Mobile { get; }

    public Browser(bool mobile = false)
    {
        Mobile = mobile;
        var o = new ChromeOptions();
        if (Environment.GetEnvironmentVariable("HEADLESS") != "0") o.AddArgument("--headless=new");
        o.AddArguments("--disable-gpu", "--no-sandbox", "--lang=ro-RO", "--disable-search-engine-choice-screen");
        if (mobile)
            o.EnableMobileEmulation(new ChromiumMobileEmulationDeviceSettings
            {
                Width = 360, Height = 780, PixelRatio = 2, EnableTouchEvents = true,
                UserAgent = "Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Mobile Safari/537.36"
            });
        else o.AddArgument("--window-size=1366,1000");
        Driver = new ChromeDriver(o);
        Driver.Manage().Timeouts().ImplicitWait = TimeSpan.Zero;
    }

    public WebDriverWait Wait(int seconds = 15) => new(Driver, TimeSpan.FromSeconds(seconds)) { PollingInterval = TimeSpan.FromMilliseconds(150) };

    public void Go(string path)
    {
        Driver.Navigate().GoToUrl(BaseUrl + path);
        Wait().Until(d => ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState")?.ToString() == "complete");
    }

    public IWebElement El(string css, int seconds = 15)
    {
        try { return Wait(seconds).Until(d => d.FindElements(By.CssSelector(css)).FirstOrDefault(e => e.Displayed)); }
        catch (WebDriverTimeoutException) { throw new XunitException($"Nu găsesc elementul vizibil „{css}” pe {Driver.Url}"); }
    }

    public IWebElement T(string dataTest, int seconds = 15) => El($"[data-test='{dataTest}']", seconds);
    public ReadOnlyCollection<IWebElement> All(string css) => Driver.FindElements(By.CssSelector(css));
    public bool Exists(string css) => Driver.FindElements(By.CssSelector(css)).Any(e => e.Displayed);

    public void Click(IWebElement e)
    {
        Js("arguments[0].scrollIntoView({block:'center'});", e);
        try { Wait(5).Until(_ => { try { e.Click(); return true; } catch (ElementClickInterceptedException) { return false; } }); }
        catch (WebDriverTimeoutException) { Js("arguments[0].click();", e); }
        catch (ElementNotInteractableException) { Js("arguments[0].click();", e); }
    }

    public void Click(string dataTest) => Click(T(dataTest));

    /// <summary>Bifează un mat-checkbox (inputul nativ este ascuns vizual).</summary>
    public void Check(string dataTest)
    {
        var host = T(dataTest);
        var input = host.FindElement(By.CssSelector("input"));
        if (!input.Selected) Js("arguments[0].click();", input);
        Wait(5).Until(_ => input.Selected);
    }

    public void Type(IWebElement e, string text, bool clear = true)
    {
        Js("arguments[0].scrollIntoView({block:'center'});", e);
        if (clear) { e.SendKeys(Keys.Control + "a"); e.SendKeys(Keys.Command + "a"); e.SendKeys(Keys.Delete); }
        e.SendKeys(text);
    }

    public void Type(string dataTest, string text) => Type(T(dataTest), text);

    public object? Js(string script, params object[] args) => ((IJavaScriptExecutor)Driver).ExecuteScript(script, args);

    public void WaitText(string css, string expected, int seconds = 15)
    {
        try { Wait(seconds).Until(d => d.FindElements(By.CssSelector(css)).Any(e => e.Displayed && e.Text.Contains(expected, StringComparison.OrdinalIgnoreCase))); }
        catch (WebDriverTimeoutException) { throw new XunitException($"Textul „{expected}” nu apare în „{css}” pe {Driver.Url}. Pagina: {Body()[..Math.Min(600, Body().Length)]}"); }
    }

    public void WaitUrl(string part, int seconds = 15)
    {
        try { Wait(seconds).Until(d => d.Url.Contains(part)); }
        catch (WebDriverTimeoutException) { throw new XunitException($"URL-ul nu conține „{part}” (este {Driver.Url})"); }
    }

    public string Body() => Driver.FindElement(By.TagName("body")).Text;

    /// <summary>Alege o opțiune din autocompletarea de ingrediente.</summary>
    public void PickIngredient(string inputTest, string text, string option)
    {
        var input = T(inputTest);
        Type(input, text);
        var opt = El($"mat-option[data-test='opt-{option}']");
        Click(opt);
        Wait().Until(_ => string.IsNullOrEmpty(input.GetAttribute("value")));
    }

    public void Login(string user)
    {
        Logout();
        Go("/autentificare");
        Type("login-email", $"{user}@tastyhub.ro");
        Type("login-password", Password);
        Click("login-submit");
        Wait().Until(d => !d.Url.Contains("/autentificare"));
        Wait().Until(_ => Js("return localStorage.getItem('tastyhub.token')") is string);
    }

    public void Logout()
    {
        if (!Driver.Url.StartsWith(BaseUrl)) Go("/");
        Js("localStorage.clear();");
    }

    /// <summary>Verifică faptul că pagina nu are scroll orizontal (afișare corectă la 360px).</summary>
    public void AssertNoHorizontalScroll()
    {
        var overflow = Convert.ToInt64(Js("return document.documentElement.scrollWidth - window.innerWidth;"));
        if (overflow > 1)
        {
            var culprit = Js(@"const w = window.innerWidth; let worst = null;
              for (const el of document.querySelectorAll('body *')) { const r = el.getBoundingClientRect();
                if (r.right > w + 1 && r.width > 0 && (!worst || r.right > worst.r)) worst = { r: r.right, d: el.tagName + '.' + el.className + ' ' + (el.getAttribute('data-test')||'') }; }
              return worst ? worst.d + ' -> ' + worst.r : '';");
            throw new XunitException($"Pagina {Driver.Url} are scroll orizontal de {overflow}px la lățimea {Js("return window.innerWidth")} ({culprit})");
        }
    }

    public void Screenshot(string name)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);
        ((ITakesScreenshot)Driver).GetScreenshot().SaveAsFile(Path.Combine(dir, name + ".png"));
    }

    public void Dispose()
    {
        try { Driver.Quit(); } catch { /* ignorăm */ }
        Driver.Dispose();
    }
}

/// <summary>Rulează testele dintr-o clasă în ordinea alfabetică a numelor (S1_, S2_, ...).</summary>
public class AlphabeticalOrderer : ITestCaseOrderer
{
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases) where TTestCase : ITestCase =>
        testCases.OrderBy(t => t.TestMethod.Method.Name, StringComparer.Ordinal);
}
