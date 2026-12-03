using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockDelayTest : DriverTest
{
    [TestMethod]
    public async Task DelayedMock()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://demo.playwright.dev/api-mocking/api/v1/fruits"]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await Task.Delay(TimeSpan.FromSeconds(1));
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json")],
                Body = """[{"name":"Mocked Fruit","id":1}]"""
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        var whileHeld = Driver.FindElement(By.TagName("body")).Text;
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        StringAssert.Contains(whileHeld, "Loading...");
        CollectionAssert.Contains(Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList(), "Mocked Fruit");
    }
}
