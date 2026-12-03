using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Response;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class ReplaceBodyTest : DriverTest
{
    [TestMethod]
    [SkipBrowser("firefox", "Firefox supports a provided body only in the beforeRequestSent phase")]
    public async Task ReplaceBody()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.ResponseStarted], new()
        {
            UrlPatterns = ["https://demo.playwright.dev/api-mocking/api/v1/fruits"]
        });
        await using var handler = await bidi.Network.ResponseStarted.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = e.Response.Status,
                Headers = [new Header("Content-Type", "application/json")],
                Body = """[{"name":"Replaced Fruit","id":1}]"""
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        var fruits = Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList();

        CollectionAssert.Contains(fruits, "Replaced Fruit");
        CollectionAssert.DoesNotContain(fruits, "Strawberry");
    }
}
