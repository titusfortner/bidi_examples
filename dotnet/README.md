# .NET

One project per library, each with the scenarios from [cases/network.md](../cases/network.md) laid out
as [CONVENTIONS.md](../CONVENTIONS.md) describes. Each project's README says how to run its tests.

| Project | Library |
|---|---|
| [Selenium/](Selenium/) | `Selenium.WebDriver`, through its low-level BiDi network module |
| [Playwright/](Playwright/) | `Microsoft.Playwright` |
| [Dramaturge/](Dramaturge/) | [Dramaturge](https://github.com/webdriverbidi-net/dramaturge), built on WebDriverBiDi.NET |

## Benchmarks

Each project also has a `Benchmark/` directory of performance tests, skipped unless `BENCHMARK` is set.
[benchmark.cs](benchmark.cs) runs them in all three projects round by round and prints the comparison,
and [dotnet-benchmarks.yml](../.github/workflows/dotnet-benchmarks.yml) runs it on GitHub Actions.
[CONVENTIONS.md](../CONVENTIONS.md#benchmarks) describes every test, the row format and the runner.

### What a handler costs on a live page

`Benchmark/LiveTest.cs` loads two live pages with a request handler and `LogTest.Baseline` loads them
with none:

| Test | Handler |
|---|---|
| `LogTest.Baseline` | none |
| `LiveTest.Observe` | logs every request, and pauses nothing |
| `LiveTest.Intercept` | pauses every request, logs it and continues it unchanged |
| `LiveTest.Process` | `Intercept` with 20 ms of awaited work per request |
| `LiveTest.MockImages` | answers every request to the page's image host with one small image |

The pages are the Selenium repository's page on GitHub, about 120 requests before its load event, and
the NBC News home page, about 450. Selenium runs handlers one at a time in the order their events
arrive; Dramaturge and Playwright start each as it arrives.

Results from 50 rounds are summarized in
[Intercepted requests need to be handled concurrently](https://gist.github.com/titusfortner/6dfb17b052fa8a2706216d61a633c0b9).
To run them again, with the browser on the runner:

```bash
gh workflow run dotnet-benchmarks.yml -f experiments="LiveTest LogTest.Baseline github.com; LiveTest LogTest.Baseline nbcnews.com" -f latencies=none -f rounds=50
```

And with the browser behind a Selenium Grid, each round trip taking 200 ms:

```bash
gh workflow run dotnet-benchmarks.yml -f experiments="LiveTest LogTest.Baseline github.com; LiveTest LogTest.Baseline nbcnews.com" -f latencies=200 -f rounds=50
```

`-f browser=firefox` runs either on Firefox. Each round is one job, and a job is red when one of its
loads failed; in 50 rounds a few NBC News loads do, when the navigation never finishes while its
requests are intercepted. The run's summary ends with a report per experiment. In it, each test's line under
`loadEventEnd ms` has the median load time, then the median over rounds of that load minus the same
library's `LogTest.Baseline` load in the same round, which is what the handler added.

To run a few rounds on this machine instead, from this directory:

```bash
BENCHMARK_CHROME=<a Chrome for Testing binary> dotnet run benchmark.cs -- 5 LiveTest LogTest.Baseline github.com
```

Add `--latency 200` for the grid, which needs `SELENIUM_SERVER_JAR` set to a `selenium-server` jar and
`toxiproxy-server` on the `PATH`. Local runs are headless unless `HEADED` is set, and a headless load of
the NBC News page makes far fewer requests, because ad servers skip headless browsers.
