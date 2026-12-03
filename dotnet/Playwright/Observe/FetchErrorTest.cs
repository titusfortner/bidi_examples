namespace Playwright.Observe;

[TestClass]
public class FetchErrorTest : BrowserTest
{
    private const string CallInvalid = "fetch('https://nonexistent.invalid/').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task LogFailedRequests()
    {
        var failures = new List<(string Url, string? Error)>();
        Page.RequestFailed += (_, request) => failures.Add((request.Url, request.Failure));

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.EvaluateAsync(CallInvalid);

        var (url, error) = failures[0];
        Assert.AreEqual("https://nonexistent.invalid/", url);
        Assert.IsFalse(string.IsNullOrEmpty(error));
    }
}
