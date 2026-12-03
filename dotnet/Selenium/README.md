# Selenium .NET

Scenarios from [cases/network.md](../../cases/network.md), laid out as
[CONVENTIONS.md](../../CONVENTIONS.md) describes, using what Selenium .NET can do today: the
low-level BiDi network module from `driver.AsBiDiAsync()`. The tests pass against the current
`Selenium.WebDriver` release.

```bash
dotnet restore
```

```bash
dotnet test --filter "FullyQualifiedName~Selenium.Request.HeadersTest"
```

```bash
BROWSER=firefox dotnet test
```

`BROWSER` picks `chrome` (the default), `firefox` or `edge`. Browsers run headless unless `HEADED`
is set. MSTest has no fixture injection, so [DriverTest.cs](DriverTest.cs) is a base class that
starts a new browser for every test and quits it afterwards.

In Chrome, a classic command that waits on an intercepted request holds up the BiDi command that
would release it ([SeleniumHQ/selenium#17373](https://github.com/SeleniumHQ/selenium/issues/17373)),
so tests that intercept navigate, run scripts and wait through the BiDi browsing context.
