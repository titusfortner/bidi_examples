using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockCorsTest : DriverTest
{
    private const string CallHttpbin = "fetch('https://httpbin.org/get').then(response => response.text(), () => 'rejected')";

    [TestMethod]
    public async Task MockWithCorsHeaders()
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
                Headers = [new Header("Content-Type", "application/json"), new Header("Access-Control-Allow-Origin", "*")],
                Body = """{"mocked": true}"""
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        var result = await context.Script.EvaluateAsync<string>(CallHttpbin, awaitPromise: true);

        Assert.IsTrue((bool?)JsonNode.Parse(result!)!["mocked"]);
    }

    [TestMethod]
    public async Task MockWithoutCorsHeaders()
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
                Headers = [new Header("Content-Type", "application/json")],
                Body = """{"mocked": true}"""
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        var result = await context.Script.EvaluateAsync<string>(CallHttpbin, awaitPromise: true);

        Assert.AreEqual("rejected", result);
    }
}
