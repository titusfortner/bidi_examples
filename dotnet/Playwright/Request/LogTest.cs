using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class LogTest : BrowserTest
{
    [TestMethod]
    public async Task LogRequests()
    {
        var log = new List<(string Method, string Url)>();
        Page.Request += (_, request) => log.Add((request.Method, request.Url));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();

        var urls = log.Select(entry => entry.Url).ToList();
        Assert.Contains("https://demo.playwright.dev/api-mocking/", urls);
        Assert.Contains("https://demo.playwright.dev/api-mocking/api/v1/fruits", urls);
    }
}
