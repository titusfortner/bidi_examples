using OpenQA.Selenium.BiDi;

namespace Selenium.Wait;

[TestClass]
public class ResponseTest : DriverTest
{
    [TestMethod]
    public async Task WaitForResponse()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        await using var responses = await bidi.Network.ResponseCompleted.StreamAsync();

        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        var response = await responses.ReadAllAsync()
            .FirstAsync(e => e.Request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits")
            .AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(200, response.Response.Status);
    }
}
