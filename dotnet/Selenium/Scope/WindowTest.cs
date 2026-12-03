using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Scope;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class WindowTest : DriverTest
{
    [TestMethod]
    public async Task BackgroundTabOnly()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var first = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var second = (await bidi.BrowsingContext.CreateAsync(ContextType.Tab)).Context;
        await first.ActivateAsync();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            Contexts = [second],
            UrlPatterns = ["https://httpbin.org/headers"]
        });
        await using var handler = await second.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
            });
        });

        await first.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        Driver.SwitchTo().Window(first.Id);
        var firstEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;
        await second.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        Driver.SwitchTo().Window(second.Id);
        var secondEcho = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.IsNull(firstEcho["headers"]!["X-Test"]);
        Assert.AreEqual("1", (string?)secondEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task TabOpenedLater()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/headers"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
            });
        });

        var tab = (await bidi.BrowsingContext.CreateAsync(ContextType.Tab)).Context;
        await tab.NavigateAsync("https://httpbin.org/headers", new() { Wait = ReadinessState.Complete });
        Driver.SwitchTo().Window(tab.Id);
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("1", (string?)echo["headers"]!["X-Test"]);
    }
}
