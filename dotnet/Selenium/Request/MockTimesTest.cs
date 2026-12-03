using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockTimesTest : DriverTest
{
    private const string CallGet = "fetch('/get').then(response => response.status)";

    [TestMethod]
    public async Task MockFirstCall()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var mock = await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://demo.playwright.dev/api-mocking/api/v1/fruits"]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.RemoveInterceptAsync(mock.Intercept);
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json")],
                Body = """[{"name":"Mocked Fruit","id":1}]"""
            });
        });

        var wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));
        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        wait.Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        var first = Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList();
        await context.ReloadAsync(new() { Wait = ReadinessState.Complete });
        wait.Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        var second = Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList();

        CollectionAssert.Contains(first, "Mocked Fruit");
        CollectionAssert.Contains(second, "Strawberry");
    }

    [TestMethod]
    public async Task FailThenSucceed()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var mock = await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/get"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.RemoveInterceptAsync(mock.Intercept);
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new() { StatusCode = 503 });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var first = await context.Script.EvaluateAsync<int>(CallGet, awaitPromise: true);
        var second = await context.Script.EvaluateAsync<int>(CallGet, awaitPromise: true);

        Assert.AreEqual(503, first);
        Assert.AreEqual(200, second);
    }
}
