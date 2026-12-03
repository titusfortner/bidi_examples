using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;

namespace Selenium.Wait;

[TestClass]
public class RequestTest : DriverTest
{
    [TestMethod]
    public async Task WaitForRequest()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        await using var requests = await bidi.Network.BeforeRequestSent.StreamAsync();

        Driver.Navigate().GoToUrl("https://httpbin.org/forms/post");
        Driver.FindElement(By.XPath("//button[text()='Submit order']")).Click();
        var request = await requests.ReadAllAsync()
            .FirstAsync(e => e.Request.Url == "https://httpbin.org/post")
            .AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual("POST", request.Request.Method);
    }
}
