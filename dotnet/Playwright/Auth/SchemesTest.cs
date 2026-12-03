namespace Playwright.Auth;

[TestClass]
public class SchemesTest : BrowserTest
{
    [TestMethod]
    public async Task Digest()
    {
        var context = await Browser.NewContextAsync(new() { HttpCredentials = new() { Username = "admin", Password = "admin" } });
        var page = await context.NewPageAsync();

        await page.GotoAsync("https://the-internet.herokuapp.com/digest_auth");

        Assert.Contains("Congratulations!", await page.InnerTextAsync("body"));
    }
}
