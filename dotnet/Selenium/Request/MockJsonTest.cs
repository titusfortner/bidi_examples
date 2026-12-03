using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockJsonTest : DriverTest
{
    private static readonly string FruitsFile = Path.Combine(AppContext.BaseDirectory, "fixtures", "fruits.json");

    [TestMethod]
    public async Task MockInline()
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
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json")],
                Body = """[{"name":"Mocked Fruit","id":1}]"""
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        var fruits = Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList();

        CollectionAssert.Contains(fruits, "Mocked Fruit");
        CollectionAssert.DoesNotContain(fruits, "Strawberry");
    }

    [TestMethod]
    public async Task MockFromFile()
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
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json")],
                Body = File.ReadAllText(FruitsFile)
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        var fruits = Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList();

        CollectionAssert.Contains(fruits, "Fixture Apple");
        CollectionAssert.Contains(fruits, "Fixture Banana");
    }
}
