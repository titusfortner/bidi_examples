using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class HeadersTest : DriverTest
{
    private const string CallHeaders = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.text())";

    [TestMethod]
    public async Task AddHeader()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/headers"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("Authorization", "Bearer token-123")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallHeaders, awaitPromise: true))!)!;

        Assert.AreEqual("Bearer token-123", (string?)echo["headers"]!["Authorization"]);
    }

    [TestMethod]
    public async Task RemoveHeader()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/headers"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers.Where(header => !header.Name.Equals("X-App-Version", StringComparison.OrdinalIgnoreCase))]
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallHeaders, awaitPromise: true))!)!;

        Assert.IsNull(echo["headers"]!["X-App-Version"]);
    }

    [TestMethod]
    public async Task ReplaceHeader()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/headers"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers.Where(header => !header.Name.Equals("X-App-Version", StringComparison.OrdinalIgnoreCase)),
                    new Header("X-App-Version", "2.0")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallHeaders, awaitPromise: true))!)!;

        Assert.AreEqual("2.0", (string?)echo["headers"]!["X-App-Version"]);
    }
}
