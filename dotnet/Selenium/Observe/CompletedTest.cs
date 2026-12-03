using System.Collections.Concurrent;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Observe;

[TestClass]
public class CompletedTest : DriverTest
{
    [TestMethod]
    public async Task ExchangeLog()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var log = new ConcurrentQueue<(string Method, string Url, int Status)>();
        await using var recorder = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
            log.Enqueue((e.Request.Method, e.Request.Url, e.Response.Status)));

        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        CollectionAssert.Contains(log.ToList(), ("GET", "https://demo.playwright.dev/api-mocking/", 200));
        CollectionAssert.Contains(log.ToList(), ("GET", "https://demo.playwright.dev/api-mocking/api/v1/fruits", 200));
    }
}
