using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockResourceTest : DriverTest
{
    private static readonly string LogoFile = Path.Combine(AppContext.BaseDirectory, "fixtures", "logo.svg");

    [TestMethod]
    public async Task MockStylesheet()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (new Uri(e.Request.Url).AbsolutePath.EndsWith(".css"))
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "text/css")],
                    Body = "body { background-color: rgb(255, 0, 0) !important; }"
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/hovers", new() { Wait = ReadinessState.Complete });
        var color = await context.Script.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor", awaitPromise: false);

        Assert.AreEqual("rgb(255, 0, 0)", color);
    }

    [TestMethod]
    public async Task MockScript()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (new Uri(e.Request.Url).AbsolutePath.EndsWith(".js"))
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "text/javascript")],
                    Body = "document.getElementById('root').textContent = 'mocked script';"
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElement(By.Id("root")).Text != "");

        Assert.AreEqual("mocked script", Driver.FindElement(By.Id("root")).Text);
    }

    [TestMethod]
    public async Task MockImage()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            if (new Uri(e.Request.Url).AbsolutePath.EndsWith(".jpg"))
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "image/svg+xml")],
                    Body = File.ReadAllBytes(LogoFile)
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/hovers", new() { Wait = ReadinessState.Complete });

        Assert.AreEqual("40", Driver.FindElement(By.CssSelector(".figure img")).GetDomProperty("naturalWidth"));
    }

    [TestMethod]
    public async Task MockDocument()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://example.com/"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "text/html")],
                Body = "<h1>Mocked Page</h1>"
            });
        });

        await context.NavigateAsync("https://example.com/", new() { Wait = ReadinessState.Complete });

        Assert.AreEqual("Mocked Page", Driver.FindElement(By.TagName("h1")).Text);
    }
}
