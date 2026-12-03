namespace Playwright.Auth;

[TestClass]
public class CredentialsTest : BrowserTest
{
    [TestMethod]
    public async Task Credentials()
    {
        var context = await Browser.NewContextAsync(new() { HttpCredentials = new() { Username = "admin", Password = "admin" } });
        var page = await context.NewPageAsync();

        await page.GotoAsync("https://the-internet.herokuapp.com/basic_auth");

        Assert.Contains("Congratulations! You must have the proper credentials.", await page.InnerTextAsync("body"));
    }
}
