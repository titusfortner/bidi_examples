using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class CookiesTest : DriverTest
{
    [TestMethod]
    public async Task AddCookie()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/cookies"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new() { Cookies = [new CookieHeader("flavor", "mint")] });
        });

        await context.NavigateAsync("https://httpbin.org/cookies", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("""{"flavor":"mint"}""", echo["cookies"]!.ToJsonString());
    }

    [TestMethod]
    public async Task DropCookie()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await context.NavigateAsync("https://httpbin.org/cookies/set?flavor=vanilla", new() { Wait = ReadinessState.Complete });

        // Setting the cookie redirects to /cookies, so the intercept is added only after it.
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/cookies"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new() { Cookies = [] });
        });

        await context.NavigateAsync("https://httpbin.org/cookies", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("{}", echo["cookies"]!.ToJsonString());
    }
}
