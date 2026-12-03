namespace Playwright.Response;

[TestClass]
public class NavigationStatusTest : BrowserTest
{
    [TestMethod]
    public async Task NavigationStatus()
    {
        var notFound = await Page.GotoAsync("https://the-internet.herokuapp.com/status_codes/404");
        var found = await Page.GotoAsync("https://the-internet.herokuapp.com/status_codes/200");

        Assert.AreEqual(404, notFound!.Status);
        Assert.AreEqual(200, found!.Status);
    }
}
