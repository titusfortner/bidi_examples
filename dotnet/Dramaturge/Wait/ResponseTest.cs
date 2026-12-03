using Dramaturge.MSTest;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Wait;

[TestClass]
public class ResponseTest : PageTest
{
    [TestMethod]
    public async Task WaitForResponse()
    {
        ResponseCompletedEventArgs response = await Page.RunAndWaitForResponseAsync(
            () => Page.NavigateAsync("https://demo.playwright.dev/api-mocking/"),
            "https://demo.playwright.dev/api-mocking/api/v1/fruits");

        Assert.AreEqual(200UL, response.Response.Status);
    }
}
