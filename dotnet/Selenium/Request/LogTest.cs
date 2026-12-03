using System.Collections.Concurrent;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

[TestClass]
public class LogTest : DriverTest
{
    [TestMethod]
    public async Task LogRequests()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var log = new ConcurrentQueue<(string Method, string Url)>();
        await using var logger = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => log.Enqueue((e.Request.Method, e.Request.Url)));

        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(driver => driver.FindElements(By.TagName("li")).Count > 0);

        var urls = log.Select(entry => entry.Url).ToList();
        CollectionAssert.Contains(urls, "https://demo.playwright.dev/api-mocking/");
        CollectionAssert.Contains(urls, "https://demo.playwright.dev/api-mocking/api/v1/fruits");
        CollectionAssert.Contains(Driver.FindElements(By.TagName("li")).Select(item => item.Text).ToList(), "Strawberry");
    }
}
