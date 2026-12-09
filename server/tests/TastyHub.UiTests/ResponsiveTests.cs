namespace TastyHub.UiTests;

/// <summary>Ecranele pentru utilizatori autentificați se afișează fără scroll orizontal la 360px (doar citire).</summary>
[Collection("UI")]
public class ResponsiveTests : IDisposable
{
    private readonly Browser b = new(mobile: true);
    public void Dispose() => b.Dispose();

    [Theory]
    [InlineData("admin", "/admin")]
    [InlineData("admin", "/profil")]
    [InlineData("admin", "/notificari")]
    [InlineData("admin", "/colectii")]
    [InlineData("radu", "/panou-influencer")]
    [InlineData("mihai", "/publica")]
    [InlineData("mihai", "/camara")]
    [InlineData("mihai", "/reteta/1")]
    [InlineData("mihai", "/provocari")]
    public void Ecranele_cu_cont_se_afiseaza_corect_la_360px(string user, string path)
    {
        b.Login(user);
        b.Go(path);
        b.El("main h1, main h2");
        Thread.Sleep(600);
        b.AssertNoHorizontalScroll();
        b.Screenshot($"m360{path.Replace('/', '_')}");
    }
}
