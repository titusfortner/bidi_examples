using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class BlockTest : DriverTest
{
    private const string CallHttpbin = "fetch('https://httpbin.org/get').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task BlockHost()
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
            await bidi.Network.FailRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        var result = await context.Script.EvaluateAsync<string>(CallHttpbin, awaitPromise: true);
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        Assert.AreEqual("rejected", result);
        CollectionAssert.Contains(Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList(), "Strawberry");
    }

    [TestMethod]
    public async Task BlockExtension()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (new Uri(e.Request.Url).AbsolutePath.EndsWith(".jpg"))
                await bidi.Network.FailRequestAsync(e.Request.Request);
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/hovers", new() { Wait = ReadinessState.Complete });

        Assert.AreEqual("0", Driver.FindElement(By.CssSelector(".figure img")).GetDomProperty("naturalWidth"));
    }

    [TestMethod]
    public async Task BlockResourceType()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (e.Request.Destination == "image")
                await bidi.Network.FailRequestAsync(e.Request.Request);
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/hovers", new() { Wait = ReadinessState.Complete });

        Assert.AreEqual("0", Driver.FindElement(By.CssSelector(".figure img")).GetDomProperty("naturalWidth"));
    }
}
