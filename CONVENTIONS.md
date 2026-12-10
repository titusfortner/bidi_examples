# Conventions

How every project in this repo is laid out. They were fixed by doing one scenario, `request/headers`,
in the three Python projects; those files are the reference.

## One scenario, one file

[cases/network.md](cases/network.md) lists the scenarios. Each scenario is one file per project, named
from its id, and each row of its test table is one test, named from the row.

| Language | `request/headers`, test `add_header` |
|---|---|
| Python | `request/test_headers.py`, `test_add_header` |
| Java | `request/HeadersTest.java`, `addHeader` |
| .NET | `Request/HeadersTest.cs`, `AddHeader` |
| JavaScript | `request/headers.spec.ts`, `add header` |
| Ruby | `request/headers_spec.rb`, `add header` |

A file holds the tests of its scenario and nothing else. A scenario the catalog lists with no site has
no file in any project.

## A minimal harness

Each project has one fixture file (`conftest.py` in Python) that starts the browser and hands the test
a driver or a page. Where the test framework has no fixtures, as with MSTest, that file is a base
class, and it holds generic setup and teardown only. There are no helper modules or shared utilities,
and nothing about network handling lives outside the test. A test should read top to bottom on its own.

- **Browser.** The environment variable `BROWSER` picks it. Selenium takes `chrome` (the default),
  `firefox` or `edge`. Playwright takes `chromium` (the default), `firefox` or `webkit`.
- **Headless.** Browsers run headless unless `HEADED` is set.
- **Grid.** In the .NET projects, `SELENIUM_REMOTE_URL` set to a Selenium Grid's URL starts the browser
  on the grid instead of on this machine. Selenium uses `RemoteWebDriver`, Dramaturge
  `LaunchUsingRemoteGrid` (which takes headless and Firefox's preference as session capabilities, not
  launch options), and Playwright reads the variable itself, for Chromium and Edge only, and connects
  over the grid's CDP endpoint.
- **A new browser for every test**, so nothing is cached between tests.
- **Firefox starts with its JSON viewer off** (`devtools.jsonview.enabled` is false), so a JSON page's
  body text is the plain JSON in every browser.
- **A browser that cannot run an example** skips it for that browser with a one-line reason, for
  example `@pytest.mark.skipif(os.environ.get("BROWSER") == "firefox", reason="...")`.

## URLs

Tests run against the public sites named in the catalog. URLs are written out in the test. There is no
base URL setting.

Where the catalog says "the page calls" a URL, the test runs `fetch` in the page and reads what it
resolves to. The script is a constant at the top of the file, named for what it calls:

```python
CALL_HEADERS = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"
```

Where the catalog says "the echo" for a page the test navigated to, the test parses the body text as
JSON.

## Selenium projects

No Selenium binding implements decision record 18279 yet, so a Selenium test has three parts:

```python
pytestmark = pytest.mark.xfail(
    strict=True,
    reason="pending: Selenium Python does not implement decision record 18279 yet (SeleniumHQ/selenium#18051)",
)


def test_add_header(driver):
    # Expected API:
    # driver.network.add_request_handler(
    #     ["https://httpbin.org/headers"],
    #     lambda request: request.add_header("Authorization", "Bearer token-123"),
    # )

    driver.get("https://httpbin.org/html")
    headers = driver.execute_script(CALL_HEADERS)["headers"]

    assert headers.get("Authorization") == "Bearer token-123"
```

**The expected block** is the code the binding is expected to accept, commented out in the place it
will run.

- Its first line is exactly `Expected API:` in the language's line comment, so the blocks can be found
  by searching for it.
- Every following line is the code with the comment marker and one space in front. Uncommenting is
  removing that prefix.
- A blank line ends it.
- It is a first draft of the likely shape, not a specification. Take the names from the source for
  that binding:

  | Binding | Source for names |
  |---|---|
  | Python | [PR 18051](https://github.com/SeleniumHQ/selenium/pull/18051) |
  | Java | the record's Java examples |
  | Ruby | the record's Ruby examples and [PR 18409](https://github.com/SeleniumHQ/selenium/pull/18409) |
  | .NET, JavaScript | a direct transliteration of the record, with a line in the file saying so |

**The rest of the test is live**: the navigation, the interaction and the assertion run as written.

**The pending marker** covers the whole file. Where the test framework can mark a test as expected to
fail, use that, so the live part still runs and is known to work: `pytest.mark.xfail(strict=True)` in
Python, `pending` in RSpec. Otherwise disable the test with the same reason. The reason is always

```
pending: Selenium <Language> does not implement decision record 18279 yet (<tracking link>)
```

with the binding's PR as the link, or the tracking issue `SeleniumHQ/selenium#18019` when there is
none. A pending test must fail on its assertion, not on an error, so read values in a way that cannot
raise (`headers.get(...)`, not `headers[...]`).

When the binding ships, the change is: uncomment the block and delete the marker. Because the marker
is strict, a pending test that starts passing fails the run, which is the cue to do that.

**A scenario marked `not defined`** in the catalog has no file in a Selenium project: no test, no
skipped test and no comment. The file is added when a record defines the API.

Only the .NET Selenium project also shows what works today, as a live test above the expected block.

## Benchmarks

The three .NET projects also hold performance tests of the network features, in a `Benchmark/`
directory beside the functional tests and on the same harness. A benchmark file is named for its
scenario like any other file (`Benchmark/LogTest.cs`) and has the same name and tests in every project:
one test per way of using the feature, and in `LogTest` also `Baseline`, which uses no network feature.
Each test loads one page in a newly started browser, with a 1280 x 720 viewport (Playwright's default)
set by each project's fixture file, and writes one row. The site is a data row, with
the URL written out; any other data row value is the test's variant and is written after its name.
Dramaturge's `PageTest` shares one browser process per invocation, so its benchmark tests use
`NewBrowserPageTest`, which starts and closes one per test as the Selenium and Playwright harnesses do.

Where a library cannot do a test, the test is absent from that project:

| File | What it measures | Absent |
|---|---|---|
| `LogTest` | log every request: `Observe`, or `Intercept` and continue | none |
| `LiveTest` | request-phase handlers on two live pages, compared with `LogTest.Baseline`: `Observe` and `Intercept` log every request with its headers and body, `Process` adds 20 ms of awaited work to `Intercept`, and `MockImages` answers every request to the page's image host with one small image | none |
| `BlockTest` | fail requests to 20 tracker, ad and image hosts of the news page: `Narrow` (the browser stops only those hosts) or `Universal` (it stops every request and the handler matches the host) | `Predicate` in Selenium and Dramaturge (below) |
| `MockTest` | answer the demo page's fruits request with a stub: `Narrow` or `Universal` | `Predicate` in Selenium |
| `HeadersTest` | add a header to every request to the site's own host: `Narrow` or `Universal` | `Predicate` in Selenium |
| `MatchTest` | add a header to `m` of the control page's 200 requests, those to `localhost` rather than `127.0.0.1`: `Narrow` or `Universal`, checked by the page | `Predicate` in Selenium |
| `BodyTest` | response bodies of 10 scripts of 1 KB, 100 KB or 1 MB: `None` observes without collecting them, `All` collects and reads every one and checks it byte for byte | none |
| `ReliabilityTest` | `Aborted`: continue a request 500 ms after the page aborted it (and, as a control, one it did not); `Closed`: close the browser while a handler holds a request for 3 s; `Unwaited`: end the session right after the load while each observer call does 5 s or 10 s of awaited or blocking work, and write what became of each call and how long each closing call took to a `.closing.jsonl` file beside the rows ; `Throws`: an intercept handler (or observer) throws for one request without continuing it, with a 10 s navigation timeout, and what became of the load and where the exception surfaced go to a `.throws.jsonl` file (no row) | Dramaturge `Unwaited` and `Throws` observe: no per-request observer |
| `SequenceTest` | Selenium only: 30 loads of `control/burst/200` in one browser with no feature in use, the same URL or a changing query string (`same-01` to `varied-30`), run as `Selenium` and `Selenium-uc` to see whether the default user context's cost grows | Playwright and Dramaturge: their contexts are always new |
| `WaitTest` | wait for one response during the load: `Observe` with the library's own wait, or `Intercept` it in the response phase and let it through | Dramaturge `Intercept`: Dramaturge has no response-phase interception |
| `WorkTest` | a handler doing work on every request, as each library dispatches it: `Observe` or `Intercept`, with the work as the variant; `RequestAndResponse` intercepts every request and every response with no, 20 ms or 100 ms of awaited work in each handler | Dramaturge `Observe`: `Page` has no request event and `NetworkTrafficMonitor` has no per-request callback |

The live sites are a selenium.dev documentation page, a Wikipedia article, the NBC News home page, the
Selenium repository's page on GitHub and Playwright's api-mocking demo page. `LogTest` runs on all five
and on the control page, `LiveTest` on the GitHub page (about 120 requests before its load event) and
the NBC News page (about 450, many from third-party ads), `BlockTest` on the Fox News home page, whose
hosts its list names, `MockTest` and `WaitTest` on the demo page, `HeadersTest` on the article and the
demo page, `MatchTest` on `burst/200?match=1` and `?match=10`, `WorkTest` on the article, the NBC News
page, the GitHub page and the control page's bursts, and `BodyTest` and `ReliabilityTest` on the control
page only.

**The control page** is served by the runner on this machine, at `http://127.0.0.1:8740/control/` (the runner stops if the port is taken), so
that two loads are the same page and its own network time is near zero. It has two shapes, with the
number of requests in the URL: `burst/{n}`, a document with `n` scripts in its HTML, which the browser
requests together, and `chain/{n}`, a document with one script whose response adds the next, `n` in all,
so they are requested one after another. Every request is same-origin, each script has its own URL, every
response has `Cache-Control: no-store`, and the load event waits for all `n`. `?data={k}` adds `k` images
with `data:` URLs, which Selenium and Dramaturge's monitor report to handlers and Playwright does not.
A third shape, `waves/{d}/{w}`, has `w` scripts in its HTML, and the last of each wave to run adds the
next `w`, `d` waves in all, so requests come `w` at a time. `?match={m}` asks for a burst's first `m`
scripts from `localhost` instead, and a script sent with an `X-Benchmark` header records its host in
`window.benchmarkHeaders`. `LogTest` loads bursts and chains at 10, 50 and 200, waves at 5x20, 5x40 and
10x20, `burst/10?data=200`, and `kinds`. `kinds` redirects to a document with one request of each
kind (stylesheet, font, script, image, `data:` image, iframe and an image in it, favicon, fetch, XHR,
POST, a cross-origin fetch with a preflight, beacon, worker and a fetch from it, WebSocket, a 404, a
redirect), every URL carrying a token for the load, and the runner writes every request it receives to
the run's `.server.tsv`, the record of what the browser really sent. A last iframe, `gate`, is held by
the server until the requests the page's scripts start have arrived (or 5 s), so the load event comes
after them. `kinds?read` is the same page with every fetch's body read by the script. `bodies/{n}/{b}` has `n` scripts whose bodies are `b` bytes, known from the URL. `abort`
starts a fetch and aborts it 100 ms later; `pending` starts a fetch after the load event. `dotnet run benchmark.cs -- --serve` serves it alone, for
running a test by hand.

`Narrow` is a different mechanism in each library: Selenium puts URL patterns on the intercept and
Dramaturge a `filter:` on the route, so the browser stops only the matches, while Playwright's server
stops every request in the browser and forwards only those matching a glob route to the client.
`Universal` means the same in all three: every request is held and the handler itself decides, continuing
the ones it does not change. `Predicate` is a route with a condition on the URL, in Playwright and
Dramaturge: every request still makes the trip to the client, but the library asks the condition and
continues the requests it rejects without calling the handler, so the condition logs each request.
Selenium has no condition apart from the handler, so it has no `Predicate`. Selenium's `Narrow` handler
is still called for every request, because its `BeforeRequestSent` subscription is session-wide; it
returns at once for requests the browser did not hold, so `requests_seen` and `requests_held` differ.

`WorkTest`'s variants are `blocking` (append a line to a file, flush it, then `Thread.Sleep(20)`),
`awaited` (`Task.Delay(20)`) and `command` (read the page's title from the browser). On the control page
the work is timed: `awaited-{t}` waits `t` with `Task.Delay` and `computing-{t}` keeps a thread busy for
`t`, at 20 ms, 1 s and 5 s. Playwright calls a
handler on its dispatcher thread and holds it until the handler's first `await`, so it also has
`blocking-after-await`, the same work after `await Task.Yield()`; its `blocking` holds the dispatcher, as
the other two libraries' `blocking` runs at the handler's start. In Selenium and Dramaturge a command
sent while the document request is held does not return, so no library sends the command for the
document request.

`LiveTest` is the pair to read for what a handler costs on a real page: each of its tests against
`LogTest.Baseline` on the same site in the same round. Its handlers do what a user's logging handler
does, writing each request's method, URL, headers and body to a file, and `Intercept` then continues
the request unchanged, so everything it adds to the load is overhead. `MockImages` is narrow: the
browser holds only requests to the image host (`media-cldnry.s-nbcnews.com`, `avatars.githubusercontent.com`)
and the test fails if it held none. Dramaturge's `Observe` and its request bodies use the group's
WebDriverBiDi driver, because `Page` has no request event and `Route` has no body.

- **The gate.** `BENCHMARK` names the file rows are appended to. Unset, every benchmark test is skipped
  by the `BenchmarkOnly` attribute, so a plain `dotnet test` never loads a site for them. Selenium's
  benchmark classes are also `[DoNotParallelize]`, so one page loads at a time.
- **Measurements stay in the test.** The handler records each request it is called for (method, URL,
  status when it has one, whether the browser held it, and when it started) and times each hold. The
  page timings, the browser version, the viewport and the page's own list of requests (its navigation
  entry and resource timing entries, with their start times) come from the script constant `ReadPage`,
  whose text is the same in every project. The fixture file gains only the gate, `BenchmarkRow`, which
  writes the row and the request lines, and the viewport. The viewport is set the way each library
  offers it: Playwright's context `ViewportSize`, Dramaturge's `BrowserOptions.Viewport` in
  `NewBrowserPageTest`, and in Selenium a BiDi `browsingContext.setViewport` when the driver starts,
  which applies to the functional tests too. Each fixture also gives a navigation 10 minutes instead of
  the libraries' 30 s default: a load that times out writes no row, and with every request held from a
  distance the NBC News page takes minutes to reach its load event.
- **One browser.** `BENCHMARK_CHROME` names a Chrome for Testing binary and `BENCHMARK_CHROMEDRIVER` its
  chromedriver. Locally Selenium passes them as `BinaryLocation` and the driver service, Playwright as
  `ExecutablePath`, and Dramaturge as `AtLocation` (its own launcher reads the driver from
  `CHROMEDRIVER_EXECUTABLE`). On a grid the grid starts the browser, so the runner configures it there.
  With `BROWSER=firefox`, `BENCHMARK_FIREFOX` names a Firefox binary for Selenium and Dramaturge and
  `BENCHMARK_GECKODRIVER` the geckodriver Selenium starts it with. Playwright cannot drive a stock
  Firefox, so it runs the patched Firefox it installs itself, and its rows' `browser_binary` is empty.
- **Headed or headless.** A benchmark run is headless unless `HEADED` is set, like the functional tests,
  and the metadata records which. Ad servers skip browsers that identify as headless, so a headless load
  of an ad-heavy page makes far fewer requests; the workflow runs headed for that reason.
- **How the browser was launched** is the row's `launch`: `chromedriver` or `geckodriver` (Selenium),
  `pipe` (Playwright, through its node driver), `websocket` (Dramaturge launching the browser itself,
  in Chrome with its own BiDi mapper), `grid`, or `server` (Playwright connected to its own server). `BENCHMARK_DRAMATURGE_LAUNCH=chromedriver` makes Dramaturge launch through chromedriver
  (`LaunchUsingDriver`), so that its mapper and chromedriver's can be told apart.
- **The user context** is the row's `user_context`. Playwright loads in a new browser context and
  Dramaturge in a new user context; Selenium loads in the session's default one unless
  `BENCHMARK_SELENIUM_USER_CONTEXT=new`, which opens a tab in a new user context and closes the default
  tab, so tests that use the first top-level context use the new one. `BENCHMARK_CHROME_ARGS` adds
  arguments to Selenium's Chrome on this machine, to compare its launch with another library's.
- **A warm-up load.** The first load of a process is slower, so when `BENCHMARK` is set each project's
  `[AssemblyInitialize]` starts a browser the way the fixture does, loads `control/burst/10` and closes
  it, writing no row. While that browser is open it appends one JSON line to the file
  `BENCHMARK_LAUNCHES` names: the library, the launch and user context, the page's settings
  (`devicePixelRatio`, colour scheme, language, viewport, user agent), how long the warm-up took, and the command lines
  of the processes it started (the driver, Playwright's node driver, the browser), found among the
  descendants of the test process, or of the grid's process (`BENCHMARK_GRID_PID`) on a grid.
- **Handler errors do not lose the load.** A handler catches its errors and the test passes them to
  `BenchmarkRow`, which counts them on the row (`handler_errors`) and writes each one to a third file
  beside the rows, its name ending `.errors.tsv`. A test fails only when the page did not load (or,
  in `MockTest`, the stub was not shown); then it writes no row, and the runner writes one for it.
- **When the test can go on.** Right after the navigation returns, each test notes the client clock,
  sends one command (it reads `document.title`), and notes the clock again: `navigated_ms` and
  `next_command_ms`. `WaitTest` has neither, because its finish line is when its wait returns.
- **Counts stop at the load event.** The load event is where `load_ms` ends, so the
  counts on a row are of requests that started before `loadEventEnd`. A request whose URL is in the
  page's list exactly once, as every request on the control page is, is placed by the page's own start
  time for it, the same way in every library. Otherwise a handler's start time is an
  epoch time compared with the page's `timeOrigin` plus `loadEventEnd`: Selenium uses the event's
  `Timestamp`, Dramaturge the request's `Timings.TimeOrigin` (route) or `StartedDateTime` (monitor),
  and a Playwright route the client clock when it is called. Playwright's `Request.Timing.StartTime`
  is a `float`, too coarse for an epoch time, so the `Page.Response` observer records none and its
  requests are placed by finding their URL in the page's list.
- **A second finish line.** The browser does not wait for an observer, and a waited-for or stubbed
  response may come after the load event, so `WorkTest`, `WaitTest` and `MockTest` also record when the
  feature's work was done, as `finish_ms` from the page's time origin. In `WorkTest` that is when the last
  handler for a request that started before the load event returned; the test waits until every handler
  called has returned and none has been called for a second, and then reads the page. In `WaitTest` it is
  when the test's code has the response: `Observe` when the wait returns, which in each library's wait as
  the examples write it is not before the navigation has returned, and `Intercept` when the handler is
  called with the response. Both are on the client clock. In `MockTest` it is the stubbed response's
  `responseEnd` in the page's resource timing, read once the page shows the stub, on the page's clock:
  the list may already be on the page when the test looks, so the time it is seen would measure the
  test, not the stub.
- **A row** is one tab-separated line, with a header line when the file is new:

  | Column | Value |
  |---|---|
  | `run` | `BENCHMARK_RUN`, set by the runner, or `manual` |
  | `load` | an id for the load, shared with its request lines |
  | `time` | when the row was written, UTC |
  | `library`, `library_version` | from the library's assembly |
  | `browser`, `browser_version` | `BROWSER` or its default, and the version the page reports |
  | `test` | `LogTest.Intercept`, or with a variant `WorkTest.Intercept(blocking)` |
  | `site` | the data row |
  | `dom_content_loaded_ms`, `load_ms` | `domContentLoadedEventEnd` and `loadEventEnd` from navigation timing |
  | `page_requests` | entries in the page's own list that started before the load event |
  | `requests_seen` | requests the handler was called for that started before the load event |
  | `requests_held` | of those, requests the browser held for it |
  | `hold_ms` | total time from the handler's start to its continue returning, for those held requests |
  | `page_requests_total`, `requests_seen_total` | the same two lists uncut, as they stood when the page was read |
  | `finish_ms` | when the feature's work was done, from the page's time origin; empty for tests without a second finish line |
  | `viewport` | `innerWidth` x `innerHeight` as the page reports it |
  | `grid` | host and port of `SELENIUM_REMOTE_URL`, or of Playwright's server; empty when the library started the browser on this machine |
  | `latency_ms` | the round-trip latency the runner added between the test and the grid (`BENCHMARK_LATENCY_MS`); empty without `--latency` |
  | `launch` | how the browser was launched, above |
  | `browser_binary` | `BENCHMARK_CHROME` or `BENCHMARK_FIREFOX`; empty when the library chose its own browser |
  | `round` | `BENCHMARK_ROUND`, set by the runner |
  | `position` | the number of browsers the process has started, the warm-up's being 1 |
  | `navigated_ms`, `next_command_ms` | when the navigation call returned and when one command after it returned, on the client clock, from the page's time origin |
  | `handler_errors` | errors the handlers caught during the load |
  | `outcome` | `loaded`, or `failed` on a row the runner writes for a load that failed |
  | `user_context` | `default` or `new`, above |

- **Request lines** go to a second file beside the first, its name ending `.requests.tsv` in place of
  `.tsv`: one line per request per load, with `run`, `load`, `library`, `test`, `site`, `source`
  (`handler` or `page`), `method`, `url`, `status`, `blocked` (for intercepts), `initiator` (for the
  page's list), `started_ms` (from the page's time origin, on the same scale as `load_ms`) and
  `before_load` (`true`, `false`, or empty when a request has no start time and its URL is not in the
  page's list) and `finished_ms` (when the handler for it returned, from the page's time origin, where the
  test records it). Handler lines are in the order the handler was called. Every request is listed,
  including those after the load event.
- **The runner.** From `dotnet/`, `dotnet run benchmark.cs -- [rounds] [site or scenario ...]` builds the
  three projects into a directory of its own (so they can be rebuilt while it runs), serves the control
  page, and runs every benchmark test in all three, round by round (5 rounds unless given), or only those
  of the scenarios and sites given (`control/` for the control page). A scenario is a class or one of
  its tests, so `LiveTest LogTest.Baseline github.com` runs every `LiveTest` test and the baseline on
  the GitHub page. Each run is one file in
  `.local/research/network-handler-perf-data/` (`--data` changes it), with its request lines, errors,
  launch records (`.launches.jsonl`), the test results of each process (`.trx/`) and its metadata
  (`.meta.json`) beside it.
  - **One browser.** The runner needs `BENCHMARK_CHROME` (or `--chrome <binary>`) to name a Chrome for
    Testing binary, and finds the chromedriver of the same version under `~/.cache/selenium/chromedriver/`
    unless `BENCHMARK_CHROMEDRIVER` names one. It refuses to run without both, and downloads nothing.
    `--browser firefox` needs `BENCHMARK_FIREFOX` and `BENCHMARK_GECKODRIVER` instead.
  - **Order.** Locally a round runs Selenium, Selenium in a new user context (`Selenium-uc` in the
    tables), Playwright, Dramaturge and Dramaturge through chromedriver (`Dramaturge-cd`), each in its
    own process; on a grid Selenium, Playwright and Dramaturge. On Firefox there is no `Selenium-uc`
    or `Dramaturge-cd`, and no Playwright on a grid, which cannot start Playwright's Firefox.
    `--runners Selenium,Playwright,...` keeps only those named. The order
    is shuffled for each round and latency with a fixed seed (rotating it would keep every library
    behind the same one), and MSTest shuffles the tests within each process
    (`MSTest.RandomizeTestOrder`) with a seed that changes by round, library and latency and is in the
    metadata. Every process starts with the warm-up load.
  - **No load goes missing.** The runner reads each process's test results, and for every test that
    failed it writes a row with `outcome` `failed` and the error to the errors file. Per scenario and
    site it prints, for each variant and library, the loads present against the loads expected (one per
    round, at each latency), how many failed (`f`) or had handler errors (`e`), and `!` where the
    libraries that have the variant have different numbers of loads.
  - **A quiet machine.** At the start, at each round and at the end the runner records the load average,
    and the drivers, grids, proxies and test browsers it did not start. A test browser is a browser
    process started with automation flags or from a test build; it is active when its processes use 5%
    CPU or more, or it is under 10 minutes old, so browsers left idle by old runs are recorded and
    ignored. The runner refuses to start while someone else's test browsers are active, unless given
    `--busy`. On Linux each record also has the CPU's times since boot (`/proc/stat`), so the time a
    virtual machine lost to its host (`steal`) between two records can be worked out.
  - **Metadata.** `.meta.json` holds the command line, the repository's commit and whether the tree was
    clean, the machine, OS, .NET, library, browser, chromedriver, grid and Toxiproxy versions, every
    process's seed, time and result, the machine records, the first launch record of each library and
    launch, the warm-up time in all, failed loads and the grid's leaked sessions. The runner works on
    macOS and Linux; on Linux the machine also has `apparmor_restrict_unprivileged_userns`, which decides
    whether Chrome's sandbox can start. On GitHub Actions `hosted_runner` has the workflow run, attempt,
    job, experiment, commit, runner and runner image (`GITHUB_*`, `RUNNER_*`, `ImageOS`, `ImageVersion`).

  The runner prints the viewports and browser versions the rows report, rows whose page list reached
  the resource timing buffer's 250 entries (the control page raises its buffer first thing; other pages
  do not), the page settings and how the browsers were launched, then, per scenario and site, the loads,
  each variant's median, range and number of loads by library, then its difference from that library's
  `LogTest.Baseline` on that site in the same round, as the median and range over rounds, then
  the same for `finish_ms` where the scenario has it and for `next_command_ms`, and the request counts.
  For `control/kinds` it prints, per test, kind and library, in how many loads the handler saw the
  request, the browser held it for the handler, the server received it, and the page's list has it.
  In `ReliabilityTest.Closed`, `navigated_ms` and `next_command_ms` are when closing the browser started
  and returned, and `finish_ms` when the held request's handler returned.
  It then prints, per test and site, the URLs started before the load event that are in only one of the
  handler's list and the page's, or that the handler saw but the browser did not hold, with the number
  of loads for each library. Runs written before the counts were cut show `-` for them.
  `dotnet run benchmark.cs -- <data directory>` prints the same for every run in it and below, one line
  per run. `--run <name>` names a run in place of its start time and `--first-round <n>` numbers its
  rounds from n, so rounds run on separate machines join one run; a name already in `--data` is refused.
  `--grid <url>` (or `SELENIUM_REMOTE_URL` already set) runs every test on that grid: the run's name ends
  `-grid`, and the runner prints where the rows' browsers were started. The grid is started separately,
  for example `java -jar selenium-server-<version>.jar standalone --host 127.0.0.1 --selenium-manager true`,
  and its browser is whatever it was configured with.
  `--latency [<ms>[,<ms>...]]` measures what distance from the grid costs, at 0, 50, 100 and 150 ms unless
  given. The runner starts a grid from the jar `SELENIUM_SERVER_JAR` names and
  [Toxiproxy](https://github.com/Shopify/toxiproxy) (`toxiproxy-server` on the `PATH`) in front of it,
  both on this machine, and runs every round once at each latency, a fixed delay of half the value in
  each direction; `0` goes through the proxy with no delay. The grid is started with `--grid-url` set
  to the proxy's address, so each session's WebSocket (BiDi or CDP) goes through the proxy as well as
  its HTTP commands, and with a node configuration (`.grid.toml`) that starts the `BENCHMARK_CHROME`
  binary with its chromedriver for every session and has 100 slots. The grid fails to delete a session
  after Playwright has closed the browser itself, and the slot stays taken until the session's 300 s
  timeout; the slots keep that from blocking a load, and the metadata counts those sessions. The run's
  name ends `-latency`, the servers' output is in a `.servers.log` file beside the rows, and each
  table line is one variant at one latency. `--latency` also starts Playwright's own server
  (`run-server`) behind the same proxy and adds `Playwright-server` to each round: Playwright connected
  to that server instead of the grid. The server sits beside the browser, so it matches routes and
  continues the rest without crossing the latency, where through the grid Playwright's driver stays
  with the test. It is also the only way Playwright's Firefox runs at a distance. The runner also fits each variant's time against the
  latency over the latencies above 0: the slope is the number of round trips the load waited on, and
  the time it projects to no latency is the rest. Toxiproxy adds a few ms to each trip once a toxic is
  in place, so the 0 ms point, which has none, is left out of the fit and shown in the time tables. Each
  round's loads are fitted on their own, and the fit is printed as the median and range of the rounds'
  slopes, the median of their projections to no latency and of their rms residuals, and the slope
  between each pair of neighbouring latencies' medians, which shows how straight the line is. The page's timings are
  taken in the browser, so only what makes the browser wait for the test shows as a slope.
- **On GitHub Actions.** [`dotnet-benchmarks.yml`](.github/workflows/dotnet-benchmarks.yml) runs the
  runner on a hosted runner, `ubuntu-24.04` unless `macos-15` is chosen, on demand only; runs started
  together run side by side. Its `browser` input is `chrome` or `firefox` (Linux only), and the
  browsers run headed, on Linux under Xvfb.
  Each round of each experiment (the runner's scenario and site arguments) is one job on its own
  machine, with every library and every latency of that round in it, because the runner compares only
  within a round. The jobs of an experiment run with `--run gh<run id>-<attempt>-<experiment>` and
  `--first-round <round>`, so their rows form one run, and the rounds come from different machines.
  The workflow downloads the pinned Chrome for Testing build and its chromedriver (or the pinned
  Firefox and geckodriver, and Playwright's Firefox with `playwright install`), the grid jar and
  Toxiproxy, checks each against the checksum at the top of the workflow, and lifts Ubuntu's
  restriction on user namespaces so the browser's sandbox starts without a launch flag. A job writes the runner's tables to its
  summary and uploads everything the run wrote, with the console output, as one artifact named
  `dotnet-benchmark-<run id>-<attempt>-<experiment>-r<round>`, kept 90 days. A job is red when a load
  failed or the run did not finish; its data is uploaded either way. A last job reports each
  experiment's rounds together in the run's summary and in the artifact
  `dotnet-benchmark-<run id>-<attempt>-report`. Hosted plans cap the jobs running at once (on GitHub
  Free 20, of which 5 macOS), and the rest wait their turn. To start one and fetch its data:

  ```bash
  gh workflow run dotnet-benchmarks.yml -f experiments="LogTest control/; MatchTest control/" -f latencies=0,50,100,150 -f rounds=5
  ```

  `-f latencies=none` runs without the grid, each library launching its own browser; an empty value
  does not, because GitHub replaces it with the input's default.

  ```bash
  gh run download <run id> --dir .local/research/network-handler-perf-data/actions/<run id>
  ```

  Each artifact is a directory there; `dotnet run benchmark.cs -- <directory>` prints the tables of
  every run in that directory and below, so the run's directory gives each experiment's rounds together.
  [dotnet/README.md](dotnet/README.md) has the commands for the comparison of handlers on live pages.
- **Playwright in Python, Node and Java.** [`python/benchmark_handlers.py`](python/benchmark_handlers.py)
  measures whether Playwright's handlers run one at a time or overlap, under Python's sync and async
  APIs, and its ports [`javascript/benchmark_handlers.js`](javascript/benchmark_handlers.js) and
  [`java/playwright/BenchmarkHandlers.java`](java/playwright/BenchmarkHandlers.java) do the same in Node
  and Java, on the control page the runner serves (`dotnet run benchmark.cs -- --serve`). Each load
  starts its own browser from `BENCHMARK_CHROME`, holds every request (`page.route`) or listens for
  responses, and per request blocks (`time.sleep`, `Atomics.wait`, `Thread.sleep`), awaits
  (`asyncio.sleep`, `setTimeout`) or waits inside a Playwright call (`page.wait_for_timeout`,
  `page.waitForTimeout`). Rows go to `.local/research/network-handler-perf-data/handlers/`, one file
  per language, with the load event, when the next command returned, when the last handler returned,
  and the most handlers open and working at once; `python benchmark_handlers.py --report <directory>`
  prints them together. Python needs `playwright` from either Playwright project's requirements, Node
  `npm install` in `javascript/`, and Java runs from `java/playwright` as
  `java -cp <the project's classpath> BenchmarkHandlers.java [rounds]` with
  `PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1`, without which `Playwright.create()` downloads its own browsers.
  [`handler-benchmarks.yml`](.github/workflows/handler-benchmarks.yml) runs the three on hosted runners,
  one job per language, with the Chrome for Testing build of the .NET workflow, Java at the .NET
  projects' Playwright version (`-Dplaywright.version`), uploads each language's rows as
  `handler-benchmark-<run id>-<attempt>-<language>` and reports them together in the run's summary:

  ```bash
  gh workflow run handler-benchmarks.yml -f rounds=5 -f image=ubuntu-24.04
  ```

## Running

Each project has a README with its own commands. For Python:

```bash
pip install -r requirements.txt
```

```bash
pytest request/test_headers.py
```

```bash
BROWSER=firefox pytest request/test_headers.py
```

The Playwright projects also need `playwright install` once.
