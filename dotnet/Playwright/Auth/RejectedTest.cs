namespace Playwright.Auth;

[TestClass]
public class RejectedTest : BrowserTest
{
    [TestMethod]
    public async Task WrongCredentials()
    {
        var context = await Browser.NewContextAsync(new() { HttpCredentials = new() { Username = "admin", Password = "wrong" } });
        var page = await context.NewPageAsync();

        var response = await page.GotoAsync("https://the-internet.herokuapp.com/basic_auth");

        Assert.DoesNotContain("Congratulations!", await page.InnerTextAsync("body"));
        Assert.AreEqual(401, response!.Status);
    }

    [TestMethod]
    public async Task Cancel()
    {
        await Page.GotoAsync("https://the-internet.herokuapp.com/basic_auth");

        Assert.AreEqual("Not authorized", await Page.InnerTextAsync("body"));
    }
}
