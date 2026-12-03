using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.Observe;

[TestClass]
public class CompletedTest : BrowserTest
{
    [TestMethod]
    public async Task ExchangeLog()
    {
        var finished = new List<IRequest>();
        Page.RequestFinished += (_, request) => finished.Add(request);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();

        var log = new List<(string, string, int)>();
        foreach (var request in finished)
        {
            log.Add((request.Method, request.Url, (await request.ResponseAsync())!.Status));
        }
        Assert.Contains(("GET", "https://demo.playwright.dev/api-mocking/", 200), log);
        Assert.Contains(("GET", "https://demo.playwright.dev/api-mocking/api/v1/fruits", 200), log);
    }
}
