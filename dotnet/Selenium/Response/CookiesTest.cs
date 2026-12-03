using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Response;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class CookiesTest : DriverTest
{
    private const string CallGet = "fetch('/get').then(response => response.status)";

    [TestMethod]
    public async Task MockSetsCookie()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/get"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json"), new Header("Set-Cookie", "flavor=mocked; Path=/")],
                Body = "{}"
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        await context.Script.EvaluateAsync<int>(CallGet, awaitPromise: true);
        await context.NavigateAsync("https://httpbin.org/cookies", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("mocked", (string?)echo["cookies"]!["flavor"]);
    }
}
