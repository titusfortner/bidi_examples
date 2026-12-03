# BiDi Examples

Side-by-side examples of browser network handling (authentication, requests, responses, body capture)
in Selenium, Playwright, WebdriverIO and Dramaturge.

Selenium's network API is decided in decision record
[18279](https://github.com/SeleniumHQ/selenium/blob/trunk/docs/decisions/18279-network-handler-behavior.md).
This repo shows, for each thing users actually do, the code each Selenium binding is expected to accept
next to working code in the other libraries.

## How it is organized

- [cases/network.md](cases/network.md) is the list of scenarios: what the user wants, the public page
  the tests use, what each test asserts, and whether the record defines a Selenium API for it.
- [CONVENTIONS.md](CONVENTIONS.md) says how a scenario becomes a file and a test in every project.

Each language has a directory with one project per library:

```
python/      selenium/   playwright_sync/   playwright_async/
java/        selenium/   playwright/
dotnet/      Selenium/   Playwright/
```

Every scenario is one file with the same name in every project, so `request/headers` can be opened in
each and compared.

## Selenium examples

No Selenium binding implements the record yet. A Selenium example therefore holds the expected code as
a commented block in the place it will run, with the rest of the test live and the test marked
pending. The commented code is a first draft of the likely shape, not a specification. Scenarios the
record does not define have no Selenium example at all.

## Status

The Python projects have been moved to the new layout and hold one scenario, `request/headers`, done
to the conventions. The other files in the Python, Java and .NET projects predate the record and are
being replaced scenario by scenario.
