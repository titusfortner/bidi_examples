namespace Playwright.Auth;

[TestClass]
public class ByOriginTest : BrowserTest
{
    [TestMethod]
    public async Task OriginWithoutCredentials()
    {
        var context = await Browser.NewContextAsync(new()
        {
            HttpCredentials = new() { Username = "admin", Password = "admin", Origin = "https://the-internet.herokuapp.com" },
        });
        var page = await context.NewPageAsync();

        var response = await page.GotoAsync("https://httpbin.org/basic-auth/alice/wonderland");

        Assert.AreEqual(401, response!.Status);
    }
}
