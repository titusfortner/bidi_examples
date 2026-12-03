using System.Collections.Concurrent;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

[TestClass]
public class SpyTest : DriverTest
{
    private const string CallHeaders = "return fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.text())";

    [TestMethod]
    public async Task Called()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var requests = new ConcurrentQueue<RequestData>();
        await using var spy = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => requests.Enqueue(e.Request));

        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        Assert.IsTrue(requests.Any(request => request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"));
    }

    [TestMethod]
    public async Task CalledTimes()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var requests = new ConcurrentQueue<RequestData>();
        await using var spy = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => requests.Enqueue(e.Request));

        var wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));
        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        wait.Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        for (var reload = 0; reload < 2; reload++)
        {
            Driver.Navigate().Refresh();
            wait.Until(driver => driver.FindElements(By.TagName("li")).Count > 0);
        }

        Assert.AreEqual(3, requests.Count(request => request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"));
    }

    [TestMethod]
    public async Task NeverCalled()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var requests = new ConcurrentQueue<RequestData>();
        await using var spy = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => requests.Enqueue(e.Request));

        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        Assert.IsFalse(requests.Any(request =>
            request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits" && request.Method == "POST"));
    }

    [TestMethod]
    public async Task CalledWithHeader()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var requests = new ConcurrentQueue<RequestData>();
        await using var spy = await bidi.Network.BeforeRequestSent.SubscribeAsync(e =>
        {
            if (e.Request.Url == "https://httpbin.org/headers") requests.Enqueue(e.Request);
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/html");
        Driver.ExecuteScript(CallHeaders);

        var header = requests.First().Headers.First(header => header.Name.Equals("x-app-version", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual("1.0", (string)header.Value);
    }
}
