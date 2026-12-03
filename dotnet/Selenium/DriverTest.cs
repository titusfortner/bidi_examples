using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Edge;
using OpenQA.Selenium.Firefox;

[assembly: Parallelize(Workers = 4, Scope = ExecutionScope.MethodLevel)]

namespace Selenium;

// MSTest has no fixture injection, so this base class starts and quits a new browser for every test.
public abstract class DriverTest
{
    protected WebDriver Driver = null!;

    [TestInitialize]
    public void StartDriver()
    {
        var headless = Environment.GetEnvironmentVariable("HEADED") is null;

        switch (Environment.GetEnvironmentVariable("BROWSER") ?? "chrome")
        {
            case "firefox":
                var firefox = new FirefoxOptions { UseWebSocketUrl = true };
                if (headless) firefox.AddArgument("-headless");
                firefox.SetPreference("devtools.jsonview.enabled", false);
                Driver = new FirefoxDriver(firefox);
                break;
            case "edge":
                var edge = new EdgeOptions { UseWebSocketUrl = true };
                if (headless) edge.AddArgument("--headless");
                Driver = new EdgeDriver(edge);
                break;
            default:
                var chrome = new ChromeOptions { UseWebSocketUrl = true };
                if (headless) chrome.AddArgument("--headless");
                Driver = new ChromeDriver(chrome);
                break;
        }
    }

    [TestCleanup]
    public void QuitDriver()
    {
        Driver.Quit();
    }
}

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class SkipBrowserAttribute : ConditionBaseAttribute
{
    private readonly string _browser;

    public SkipBrowserAttribute(string browser, string reason) : base(ConditionMode.Exclude)
    {
        _browser = browser;
        IgnoreMessage = reason;
    }

    public override bool IsConditionMet => (Environment.GetEnvironmentVariable("BROWSER") ?? "chrome") == _browser;

    public override string GroupName => $"SkipBrowser:{_browser}";
}
