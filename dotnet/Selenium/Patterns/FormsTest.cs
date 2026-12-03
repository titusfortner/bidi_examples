using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Patterns;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class FormsTest : DriverTest
{
    [TestMethod]
    public async Task StringPattern()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://httpbin.org/headers"]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        var headersEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;
        await context.NavigateAsync("https://httpbin.org/get", new() { Wait = ReadinessState.Complete });
        var getEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("1", (string?)headersEcho["headers"]!["X-Test"]);
        Assert.IsNull(getEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task ComponentPattern()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [new PatternUrlPattern { Hostname = "httpbin.org", Pathname = "/get" }]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        var headersEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;
        await context.NavigateAsync("https://httpbin.org/get", new() { Wait = ReadinessState.Complete });
        var getEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("1", (string?)getEcho["headers"]!["X-Test"]);
        Assert.IsNull(headersEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task MixedList()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://httpbin.org/headers", new PatternUrlPattern { Hostname = "httpbin.org", Pathname = "/get" }]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        var headersEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;
        await context.NavigateAsync("https://httpbin.org/get", new() { Wait = ReadinessState.Complete });
        var getEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("1", (string?)headersEcho["headers"]!["X-Test"]);
        Assert.AreEqual("1", (string?)getEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task NarrowInCallable()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [new PatternUrlPattern { Hostname = "httpbin.org" }]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (e.Request.Url.EndsWith("/get"))
                await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
                {
                    Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        var headersEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;
        await context.NavigateAsync("https://httpbin.org/get", new() { Wait = ReadinessState.Complete });
        var getEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("1", (string?)getEcho["headers"]!["X-Test"]);
        Assert.IsNull(headersEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task GlobForwarded()
    {
        await using var bidi = await Driver.AsBiDiAsync();

        var error = await Assert.ThrowsAsync<BiDiException>(() =>
            bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/*"] }));

        StringAssert.Contains(error.Message, "invalid argument");
    }

    [TestMethod]
    public async Task InvalidPattern()
    {
        await using var bidi = await Driver.AsBiDiAsync();

        await Assert.ThrowsAsync<BiDiException>(() =>
            bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["http://[not a url"] }));
    }
}
