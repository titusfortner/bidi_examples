# .NET Dramaturge

Scenarios from [cases/network.md](../../cases/network.md), laid out as
[CONVENTIONS.md](../../CONVENTIONS.md) describes, using
[Dramaturge](https://github.com/webdriverbidi-net/dramaturge) and its MSTest base classes.

```bash
dotnet restore
```

```bash
dotnet test --filter "FullyQualifiedName~Request.HeadersTest"
```

```bash
BROWSER=firefox dotnet test --filter "FullyQualifiedName~Request.HeadersTest"
```

`BROWSER` picks `chrome` (the default), `firefox` or `edge`. Browsers run headless unless `HEADED` is
set. Dramaturge downloads the browser on first use. Each test gets a new Dramaturge browser (a user
context) with its own page, in one browser process shared by the run.
