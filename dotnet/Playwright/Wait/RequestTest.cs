using Microsoft.Playwright;

namespace Playwright.Wait;

[TestClass]
public class RequestTest : BrowserTest
{
    [TestMethod]
    public async Task WaitForRequest()
    {
        await Page.GotoAsync("https://httpbin.org/forms/post");

        var request = await Page.RunAndWaitForRequestAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Submit order" }).ClickAsync(),
            "https://httpbin.org/post");

        Assert.AreEqual("POST", request.Method);
    }
}
