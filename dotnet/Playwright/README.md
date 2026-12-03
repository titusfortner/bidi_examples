# Playwright .NET

Scenarios from [cases/network.md](../../cases/network.md), laid out as
[CONVENTIONS.md](../../CONVENTIONS.md) describes, using Playwright for .NET and MSTest.

```bash
dotnet build
```

```bash
pwsh bin/Debug/net10.0/playwright.ps1 install
```

```bash
dotnet test --filter "FullyQualifiedName~Request.HeadersTest"
```

```bash
BROWSER=firefox dotnet test
```

`BROWSER` picks `chromium` (the default), `firefox` or `webkit`. Browsers run headless unless
`HEADED` is set.

MSTest has no fixtures that hand a test its arguments, so the harness is `BrowserTest.cs`, a base class
that starts a new browser before each test and closes it after. Tests run one at a time.
