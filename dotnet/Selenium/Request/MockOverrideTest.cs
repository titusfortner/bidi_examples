using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MockOverrideTest : DriverTest
{
    private IBiDi _bidi = null!;
    private Intercept _defaultMock = null!;
    private ISubscription _defaultHandler = null!;

    [TestInitialize]
    public async Task MockDefaultFruit()
    {
        _bidi = await Driver.AsBiDiAsync();
        _defaultMock = (await _bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://demo.playwright.dev/api-mocking/api/v1/fruits"]
        })).Intercept;
        _defaultHandler = await _bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Intercepts?.Contains(_defaultMock) != true) return;
            await _bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json")],
                Body = """[{"name":"Default Fruit","id":1}]"""
            });
        });
    }

    [TestCleanup]
    public async Task DisposeBiDi()
    {
        await _defaultHandler.DisposeAsync();
        await _bidi.DisposeAsync();
    }

    [TestMethod]
    public async Task DefaultMock()
    {
        var context = (await _bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        CollectionAssert.Contains(Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList(), "Default Fruit");
    }

    [TestMethod]
    public async Task OverrideMock()
    {
        var context = (await _bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        // Two handlers would both try to settle the request, so the default is removed before the override is added.
        await _defaultHandler.DisposeAsync();
        await _bidi.Network.RemoveInterceptAsync(_defaultMock);
        var overrideMock = await _bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://demo.playwright.dev/api-mocking/api/v1/fruits"]
        });
        await using var overrideHandler = await _bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Intercepts?.Contains(overrideMock.Intercept) != true) return;
            await _bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                Headers = [new Header("Content-Type", "application/json")],
                Body = """[{"name":"Override Fruit","id":1}]"""
            });
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        CollectionAssert.Contains(Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList(), "Override Fruit");
    }
}
