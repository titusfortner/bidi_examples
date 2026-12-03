namespace Playwright.Auth;

[TestClass]
public class NewTabTest : BrowserTest
{
    [TestMethod]
    public async Task TabOpenedLater()
    {
        var context = await Browser.NewContextAsync(new() { HttpCredentials = new() { Username = "admin", Password = "admin" } });
        await context.NewPageAsync();

        var page = await context.NewPageAsync();
        await page.GotoAsync("https://the-internet.herokuapp.com/basic_auth");

        Assert.Contains("Congratulations!", await page.InnerTextAsync("body"));
    }
}
