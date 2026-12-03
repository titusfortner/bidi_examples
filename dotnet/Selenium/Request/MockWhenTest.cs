using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockWhenTest : DriverTest
{
    private const string CallGet = "fetch('/anything').then(response => response.text())";
    private const string CallPost = "fetch('/anything', {method: 'POST'}).then(response => response.text())";
    private const string CallMockQuery = "fetch('/anything?mock=1').then(response => response.text())";
    private const string CallWithHeader = "fetch('/anything', {headers: {'X-App-Version': '1.0'}}).then(response => response.text())";

    [TestMethod]
    public async Task MockGetOnly()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [new PatternUrlPattern { Protocol = "https", Hostname = "httpbin.org", Pathname = "/anything" }]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (e.Request.Method == "GET")
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "application/json")],
                    Body = """{"mocked": true}"""
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var first = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallGet, awaitPromise: true))!)!;
        var second = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallPost, awaitPromise: true))!)!;

        Assert.IsTrue((bool?)first["mocked"]);
        Assert.AreEqual("POST", (string?)second["method"]);
    }

    [TestMethod]
    public async Task MockByQuery()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [new PatternUrlPattern { Protocol = "https", Hostname = "httpbin.org", Pathname = "/anything" }]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (new Uri(e.Request.Url).Query.Contains("mock=1"))
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "application/json")],
                    Body = """{"mocked": true}"""
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var first = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallMockQuery, awaitPromise: true))!)!;
        var second = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallGet, awaitPromise: true))!)!;

        Assert.IsTrue((bool?)first["mocked"]);
        Assert.IsNotNull(second["url"]);
    }

    [TestMethod]
    public async Task MockByHeader()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [new PatternUrlPattern { Protocol = "https", Hostname = "httpbin.org", Pathname = "/anything" }]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            var versioned = e.Request.Headers.Any(header =>
                header.Name.Equals("X-App-Version", StringComparison.OrdinalIgnoreCase) && (string)header.Value == "1.0");
            if (versioned)
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "application/json")],
                    Body = """{"mocked": true}"""
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var first = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallWithHeader, awaitPromise: true))!)!;
        var second = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallGet, awaitPromise: true))!)!;

        Assert.IsTrue((bool?)first["mocked"]);
        Assert.IsNotNull(second["url"]);
    }
}
