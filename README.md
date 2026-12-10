# BiDi Examples

For the things people actually do with browser network traffic, what does the code look like in each
library? This repo answers that with side-by-side examples in Selenium, Playwright, WebdriverIO and
Dramaturge.

- **It is organized by what a user wants to do.** Every scenario is a goal someone has, such as
  mocking an API, adding a token, or reading what a form posted, written the way a user of that
  library would write it.
- **Selenium's examples are meant to be its real implementation.** The goal is running code against
  the API each binding ships. Until a binding has implemented a feature, its example holds placeholder
  code written from Selenium's accepted decision records, and that placeholder is replaced by the real
  code when the binding ships. Where no decision has been accepted, there is no Selenium example yet.
- **Differences between libraries are the point.** They appear as different code for the same goal, or
  as a missing example with a stated reason.
- **It is not a test suite for any library.** It does not check bindings against a decision record,
  track browser support, or pin down edge-case behavior.

It is for the people implementing Selenium's bindings, who need to see the intended usage in every
language, and for anyone comparing how these libraries handle the same job.

## Where Selenium is today

Selenium's network API is decided in decision record
[18279](https://github.com/SeleniumHQ/selenium/blob/trunk/docs/decisions/18279-network-handler-behavior.md).
No binding implements it yet, so every Selenium network example is currently a placeholder: the code
the binding is expected to accept, commented out in the place it will run, with the rest of the test
live and the test marked pending. The placeholder is a first draft of the likely shape, not a
specification.

## How it is organized

- [cases/network.md](cases/network.md) is the list of scenarios: what the user wants, the public page
  the tests use, what each test asserts, and whether a decision record defines a Selenium API for it.
- [CONVENTIONS.md](CONVENTIONS.md) says how a scenario becomes a file and a test in every project.

Each language has a directory with one project per library:

```
python/      selenium/   playwright_sync/   playwright_async/
java/        selenium/   playwright/
dotnet/      Selenium/   Playwright/        Dramaturge/
```

Every scenario is one file with the same name in every project, so `request/headers` can be opened in
each and compared.

The three .NET projects also hold benchmarks of the same network features, run together by
`dotnet/benchmark.cs` and described in [CONVENTIONS.md](CONVENTIONS.md#benchmarks).
[dotnet/README.md](dotnet/README.md) has the comparison of request handlers on live pages and how to
run it.

## Status

- Python Playwright (sync and async) and .NET Playwright: every scenario Playwright can do.
- .NET Dramaturge: every scenario Dramaturge can do.
- .NET Selenium: live tests of what Selenium .NET can do today with its current API. The placeholders
  for the decided API are not written yet.
- Python Selenium: one scenario, `request/headers`. Its other files predate the decision record.
- Java: predates the decision record and is being replaced.

Where a library has no test for a scenario because it cannot do it, the catalog says so and why.
