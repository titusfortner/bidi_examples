# Network scenarios

The source of truth for the network examples in this repo. Each scenario has a stable id and is one
file in every project. File and test names derive from the id and from the test names listed under it,
so `request/headers` with test `add_header` becomes `request/test_headers.py::test_add_header`,
`request/HeadersTest.java#addHeader`, `Request/HeadersTest.cs` `AddHeader`,
`request/headers.spec.ts` "add header" and `request/headers_spec.rb` "add header".

How to read an entry:

- **Record** says whether Selenium decision record
  [18279](https://github.com/SeleniumHQ/selenium/blob/trunk/docs/decisions/18279-network-handler-behavior.md)
  defines the API. `decided (n)` means it does, with the decision numbers it exercises, so Selenium
  projects get the expected code. `not defined` means Selenium has no API for it yet, so Selenium
  projects have no file for it. The other libraries get examples either way.
- **First pass** scenarios are marked ★ and are written first. The rest follow later.
- **Evidence** is where users were seen doing this: PW Playwright, WD WebdriverIO, CY Cypress,
  SE Selenium docs, tests or issues (with issue numbers), rec = motivated only by the record.
- **Site** is the public page the tests use (see [Sites](#sites)).
- Each row of the test table is one test: what it does, and the one thing it asserts.

The handler mechanics entries describe rules of the Selenium record. Other libraries show what they do
for the same setup and assert their own behavior, or leave the test out when they cannot express it.

## Index

| Id | Record | First pass |
|---|---|---|
| [`auth/credentials`](#authcredentials-) | decided (3) | ★ |
| [`auth/by_origin`](#authby_origin-) | decided (2, 3) | ★ |
| [`auth/rejected`](#authrejected-) | decided (3) | ★ |
| [`auth/cancel`](#authcancel-) | decided (3) | ★ |
| [`auth/per_challenge`](#authper_challenge-) | decided (3) | ★ |
| [`auth/unanswered`](#authunanswered) | decided (5) | |
| [`auth/change`](#authchange) | decided (1) | |
| [`auth/new_tab`](#authnew_tab) | decided (11) | |
| [`auth/exception`](#authexception) | decided (7) | |
| [`auth/schemes`](#authschemes) | decided (3) | |
| [`auth/proxy`](#authproxy) | decided (3) | |
| [`request/spy`](#requestspy-) | decided (3, 5) | ★ |
| [`request/log`](#requestlog-) | decided (3, 5) | ★ |
| [`request/block`](#requestblock-) | decided (2, 4) | ★ |
| [`request/mock_json`](#requestmock_json-) | decided (4) | ★ |
| [`request/mock_error`](#requestmock_error-) | decided (4) | ★ |
| [`request/fail`](#requestfail-) | decided (4) | ★ |
| [`request/mock_override`](#requestmock_override-) | decided (6) | ★ |
| [`request/mock_when`](#requestmock_when-) | decided (2, 4) | ★ |
| [`request/mock_times`](#requestmock_times-) | decided (1, 4) | ★ |
| [`request/mock_delay`](#requestmock_delay-) | decided (4) | ★ |
| [`request/headers`](#requestheaders-) | decided (5) | ★ |
| [`request/url`](#requesturl-) | decided (5) | ★ |
| [`request/body`](#requestbody-) | decided (5) | ★ |
| [`request/inspect`](#requestinspect) | decided (3) | |
| [`request/mock_resource`](#requestmock_resource) | decided (4) | |
| [`request/mock_document`](#requestmock_document) | decided (4) | |
| [`request/mock_redirect`](#requestmock_redirect) | decided (4) | |
| [`request/mock_cors`](#requestmock_cors) | decided (4) | |
| [`request/hold`](#requesthold) | decided (5) | |
| [`request/method`](#requestmethod) | decided (5) | |
| [`request/cookies`](#requestcookies) | not defined | |
| [`request/sources`](#requestsources) | decided (11) | |
| [`request/redirected`](#requestredirected) | decided (3, 5) | |
| [`request/real_failure`](#requestreal_failure) | decided (5) | |
| [`request/fail_reason`](#requestfail_reason) | not defined | |
| [`request_body/read`](#request_bodyread-) | decided (10) | ★ |
| [`request_body/match`](#request_bodymatch-) | decided (10, 4) | ★ |
| [`request_body/patch`](#request_bodypatch-) | decided (10, 5) | ★ |
| [`request_body/form`](#request_bodyform) | decided (10) | |
| [`request_body/binary`](#request_bodybinary) | decided (10) | |
| [`request_body/large`](#request_bodylarge) | decided (10) | |
| [`response/observe`](#responseobserve-) | decided (3) | ★ |
| [`response/navigation_status`](#responsenavigation_status-) | decided (3) | ★ |
| [`response/headers`](#responseheaders-) | decided (4, 5) | ★ |
| [`response/status`](#responsestatus-) | decided (4, 5) | ★ |
| [`response/replace_body`](#responsereplace_body-) | decided (4) | ★ |
| [`response/of_mock`](#responseof_mock) | decided (3, 4) | |
| [`response/redirect`](#responseredirect) | decided (3) | |
| [`response/cookies`](#responsecookies) | decided (4) | |
| [`observe/fetch_error`](#observefetch_error-) | not defined | ★ |
| [`observe/completed`](#observecompleted-) | not defined | ★ |
| [`response_body/read`](#response_bodyread-) | not defined | ★ |
| [`response_body/save`](#response_bodysave) | not defined | |
| [`response_body/patch`](#response_bodypatch-) | not defined | ★ |
| [`wait/response`](#waitresponse-) | not defined | ★ |
| [`wait/request`](#waitrequest) | not defined | |
| [`wait/nth`](#waitnth) | not defined | |
| [`wait/body_match`](#waitbody_match) | not defined | |
| [`wait/finished`](#waitfinished) | not defined | |
| [`wait/idle`](#waitidle) | not defined | |
| [`registration/remove`](#registrationremove-) | decided (1) | ★ |
| [`patterns/forms`](#patternsforms-) | decided (2) | ★ |
| [`patterns/invalid`](#patternsinvalid) | decided (2) | |
| [`chain/accumulate`](#chainaccumulate-) | decided (5) | ★ |
| [`chain/submit`](#chainsubmit-) | decided (4) | ★ |
| [`chain/settle_twice`](#chainsettle_twice) | decided (4) | |
| [`chain/exception`](#chainexception-) | decided (7) | ★ |
| [`chain/original`](#chainoriginal-) | decided (9) | ★ |
| [`request_body/opt_in`](#request_bodyopt_in) | decided (10) | |
| [`response/fail`](#responsefail) | decided (4) | |
| [`scope/session`](#scopesession-) | decided (11) | ★ |
| [`scope/window`](#scopewindow-) | decided (11) | ★ |
| [`scope/user_context`](#scopeuser_context) | decided (11) | |
| [`scope/both`](#scopeboth) | decided (11) | |

75 scenarios, 39 in the first pass. 62 are decided and 13 are not defined.

Three scenarios have no public page to run against yet and so have no tests: `auth/proxy`,
`request/hold` and `request_body/large`. None is in the first pass.

Decision 6 is exercised by `request/mock_override`. Decision 8 (return values are ignored) has no
scenario of its own; `request/headers` shows it in the languages where a lambda returns implicitly.

## Sites

Tests run against three public sites and assert only on things that do not drift: echoed values,
status codes, and text the test itself supplied.

| Short name | Site | Used for |
|---|---|---|
| httpbin | `https://httpbin.org` | Echoing the request it received, as JSON: `/headers`, `/get`, `/post` and `/anything` (any method). Also `/basic-auth/<user>/<password>`, `/cookies`, `/redirect/<n>`, `/status/<code>`, `/cache/<seconds>`, `/drip`, `/image/png`, a plain page at `/html`, and an order form at `/forms/post` that posts to `/post`. |
| the-internet | `https://the-internet.herokuapp.com` | `/basic_auth` and `/digest_auth` (both `admin` / `admin`), `/status_codes/<code>`, `/broken_images`, `/hovers` (three `.jpg` avatars), `/nested_frames`, `/windows` (a link that opens `/windows/new` in a new tab), `/upload`. |
| the fruit app | `https://demo.playwright.dev/api-mocking/` | A page that gets `api/v1/fruits` and lists the names. It shows `Loading...` until the JSON arrives. The real list includes `Strawberry`. |

Two other hosts appear in a few tests and are never reached: `https://example.com/`, which is always
mocked or sent elsewhere, and `nonexistent.invalid`, which does not resolve.

Three phrases recur in the tests:

- **The echo** is httpbin's JSON answer. When a test navigates to an echo URL it parses the text of the
  page body as JSON and reads `headers`, `args`, `form`, `json`, `data`, `method` or `url` from it.
  httpbin reports header names in title case (`X-Test`). Firefox is started with its JSON viewer off so
  the body is the plain JSON.
- **The page calls** a URL means the test runs `fetch(...)` in the page through the library's script
  execution and reads the resolved value: the status, the parsed JSON, or the fact that it was
  rejected. Calls to httpbin are made from `https://httpbin.org/html`, so they are same-origin.
- **The fruit mock** is status 200 with the JSON body `[{"name":"Mocked Fruit","id":1}]`. Other
  mocks of the fruit list have the same shape with a different name.

`cases/fixtures/` holds the three local files some tests answer from or upload: `fruits.json` (a fruit
list with `Fixture Apple` and `Fixture Banana`), `logo.svg` (a 40 by 40 image) and `upload.txt` (the
text `hello upload`).

## Authentication

Bearer tokens are a request header scenario, covered by `request/headers`.

### `auth/credentials` ★

One username and password for the whole session.

- Record: decided (3)
- Evidence: PW, WD, CY, SE docs
- Site: the-internet `/basic_auth`

| Test | Does | Asserts |
|---|---|---|
| `credentials` | Registers `admin` / `admin`, opens `/basic_auth`. | The page contains `Congratulations! You must have the proper credentials.` |

### `auth/by_origin` ★

Different credentials for different sites, and a site with none is not answered.

- Record: decided (2, 3)
- Evidence: PW, SE 12115
- Site: the-internet `/basic_auth`, httpbin `/basic-auth/alice/wonderland`

| Test | Does | Asserts |
|---|---|---|
| `credentials_per_origin` | Registers `admin` / `admin` for the-internet and `alice` / `wonderland` for httpbin, opens both. | the-internet shows `Congratulations!`. httpbin's JSON has `"user": "alice"`. |
| `origin_without_credentials` | Registers `admin` / `admin` for the-internet only, then requests the httpbin page. | The httpbin page is not the authenticated JSON. |

### `auth/rejected` ★

The credentials are wrong, and the test can tell that the login failed.

- Record: decided (3)
- Evidence: SE 15844 (30 comments), PW
- Site: the-internet `/basic_auth`

| Test | Does | Asserts |
|---|---|---|
| `wrong_credentials` | Registers `admin` / `wrong`, opens `/basic_auth`. | The page does not contain `Congratulations!`. Where the library reports it, the status is 401. |

### `auth/cancel` ★

Cancel the challenge and assert the unauthorized result.

- Record: decided (3)
- Evidence: SE docs and tests
- Site: the-internet `/basic_auth`

| Test | Does | Asserts |
|---|---|---|
| `cancel` | Registers a handler that cancels, opens `/basic_auth`. | The page body is `Not authorized`. |

### `auth/per_challenge` ★

A callable chooses the credentials for each challenge.

- Record: decided (3)
- Evidence: rec
- Site: the-internet `/basic_auth`, httpbin `/basic-auth/alice/wonderland`

| Test | Does | Asserts |
|---|---|---|
| `credentials_by_url` | Registers a callable that answers `admin` / `admin` when the challenge is from the-internet, `alice` / `wonderland` when it is from httpbin, and cancels anything else. Opens both. | the-internet shows `Congratulations!`. httpbin's JSON has `"user": "alice"`. |

### `auth/unanswered`

A handler looks at the challenge and settles nothing.

- Record: decided (5)
- Evidence: SE docs in every language
- Site: the-internet `/basic_auth`

| Test | Does | Asserts |
|---|---|---|
| `unanswered` | Registers a handler that only records the challenge URL, then requests `/basic_auth`. | The handler recorded the URL. The page does not contain `Congratulations!`. |

### `auth/change`

Change or remove credentials in the middle of a session.

- Record: decided (1)
- Evidence: PW
- Site: the-internet `/basic_auth`, httpbin `/basic-auth/alice/wonderland`
- Note: browsers cache accepted credentials per origin, so the second step uses the other site.

| Test | Does | Asserts |
|---|---|---|
| `change_credentials` | Registers `admin` / `admin`, opens the-internet. Removes that registration, registers `alice` / `wonderland`, opens httpbin. | `Congratulations!`, then `"user": "alice"`. |
| `remove_credentials` | Registers a callable that answers both sites, opens the-internet. Removes it, then requests the httpbin page. | `Congratulations!` first. The httpbin page is not the authenticated JSON. |

### `auth/new_tab`

Credentials apply in a tab opened later, or in one tab only.

- Record: decided (11)
- Evidence: SE 14062; narrowing to one tab is rec only
- Site: the-internet `/basic_auth`, httpbin `/basic-auth/alice/wonderland`

| Test | Does | Asserts |
|---|---|---|
| `tab_opened_later` | Registers `admin` / `admin`, opens a new tab, opens `/basic_auth` in it. | The new tab shows `Congratulations!`. |
| `one_tab_only` | Opens two tabs. Registers a callable that answers both sites, scoped to the first tab. The first tab opens the-internet, the second requests the httpbin page. | First tab: `Congratulations!`. Second tab: not the authenticated JSON. |

### `auth/exception`

The handler raises: the challenge is cancelled and the error reaches the test.

- Record: decided (7)
- Evidence: rec
- Site: the-internet `/basic_auth`

| Test | Does | Asserts |
|---|---|---|
| `handler_raises` | Registers a handler that raises, opens `/basic_auth`. | The page body is `Not authorized`. The test receives the raised error. |

### `auth/schemes`

Challenges that are not Basic: Digest, NTLM, Negotiate.

- Record: decided (3)
- Evidence: SE docs, SE 11216
- Site: the-internet `/digest_auth`
- Note: no public page offers NTLM or Negotiate, so only Digest has a test.

| Test | Does | Asserts |
|---|---|---|
| `digest` | Registers `admin` / `admin`, opens `/digest_auth`. | The page contains `Congratulations!`. |

### `auth/proxy`

A proxy asks for credentials with a 407.

- Record: decided (3)
- Evidence: SE 7911, 13461
- Site: none. It needs a proxy that demands credentials, and there is no public one to point at.

## Requests

### `request/spy` ★

Assert that an endpoint was called: at least once, exactly N times, never, and with a given header.

- Record: decided (3, 5), by intercepting
- Evidence: WD matchers, CY
- Site: the fruit app, httpbin `/headers`

Each test registers a handler that records the requests it sees and settles nothing.

| Test | Does | Asserts |
|---|---|---|
| `called` | Opens the fruit app. | At least one request for `api/v1/fruits` was recorded. |
| `called_times` | Opens the fruit app and reloads it twice. | Exactly 3 requests for `api/v1/fruits` were recorded. |
| `never_called` | Opens the fruit app. | No recorded request for `api/v1/fruits` is a `POST`. |
| `called_with_header` | The page calls httpbin `/headers` with the header `X-App-Version: 1.0`. | The recorded request has `x-app-version` with value `1.0`. |

### `request/log` ★

Record every request without slowing the traffic down.

- Record: decided (3, 5), by intercepting
- Evidence: PW, WD, SE 10248
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `log_requests` | Registers a handler that records the method and URL of every request, opens the fruit app. | The recorded URLs include the page itself and `api/v1/fruits`. The page shows `Strawberry`. |

### `request/block` ★

Block a third-party host, or block by file extension or resource type.

- Record: decided (2, 4)
- Evidence: PW, WD
- Site: the fruit app, the-internet `/hovers`
- Note: where the event carries no resource type, `block_resource_type` matches the request header
  `Sec-Fetch-Dest: image`.

| Test | Does | Asserts |
|---|---|---|
| `block_host` | Fails every request to `httpbin.org`. Opens the fruit app, then the page calls `https://httpbin.org/get`. | The call is rejected. The page shows `Strawberry`. |
| `block_extension` | Fails every request whose path ends in `.jpg`, opens `/hovers`. | The first avatar image (`.figure img`) has a `naturalWidth` of 0. |
| `block_resource_type` | Fails every image request, opens `/hovers`. | The first avatar image (`.figure img`) has a `naturalWidth` of 0. |

### `request/mock_json` ★

Respond with a status, headers and JSON, inline or from a fixture file.

- Record: decided (4)
- Evidence: PW, WD, CY
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `mock_inline` | Responds to `api/v1/fruits` with 200, `Content-Type: application/json` and the fruit mock. | The page shows `Mocked Fruit` and not `Strawberry`. |
| `mock_from_file` | Responds with the content of `cases/fixtures/fruits.json`. | The page shows `Fixture Apple` and `Fixture Banana`. |

### `request/mock_error` ★

Respond with a 500.

- Record: decided (4)
- Evidence: CY, PW
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `mock_server_error` | Responds to `api/v1/fruits` with 500 and `{"error":"mocked failure"}`. Opens the fruit app, then the page calls `api/v1/fruits`. | The call's status is 500. |

### `request/fail` ★

A network failure, which the app sees differently from a 500.

- Record: decided (4)
- Evidence: CY, PW, WD
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `fail_request` | Fails `api/v1/fruits`. Opens the fruit app, then the page calls `api/v1/fruits`. | The call is rejected. |

### `request/mock_override` ★

A default mock from setup, overridden in one test.

- Record: decided (6)
- Evidence: CY, WD
- Site: the fruit app

Setup shared by both tests registers a mock of `api/v1/fruits` with one fruit named `Default Fruit`.

| Test | Does | Asserts |
|---|---|---|
| `default_mock` | Opens the fruit app. | The page shows `Default Fruit`. |
| `override_mock` | Registers a second mock with one fruit named `Override Fruit`, opens the fruit app. | The page shows `Override Fruit`. |

### `request/mock_when` ★

Mock only some of the requests to a URL: the GET but not the POST, or only those with a given query
or header.

- Record: decided (2, 4), with the condition in the callable
- Evidence: CY, WD, PW
- Site: httpbin `/anything`

Each test registers one handler for `/anything`, with or without a query string, that responds with
`{"mocked": true}` when its condition holds, and otherwise settles nothing. A real answer is the echo, which has a `url`.

| Test | Does | Asserts |
|---|---|---|
| `mock_get_only` | Condition: the method is `GET`. The page calls `/anything` with `GET`, then with `POST`. | The first answer is the mock. The second is the echo with `method` `POST`. |
| `mock_by_query` | Condition: the query has `mock=1`. The page calls `/anything?mock=1`, then `/anything`. | The first answer is the mock. The second is the echo. |
| `mock_by_header` | Condition: the request has `X-App-Version: 1.0`. The page calls `/anything` with that header, then without. | The first answer is the mock. The second is the echo. |

### `request/mock_times` ★

The first call is mocked and later calls are real, or a 503 is followed by a 200 to exercise retry
logic.

- Record: decided (1, 4)
- Evidence: CY, WD
- Site: the fruit app, httpbin `/get`

| Test | Does | Asserts |
|---|---|---|
| `mock_first_call` | Mocks the first request for `api/v1/fruits` only. Opens the fruit app, then reloads it. | The page shows `Mocked Fruit`, then `Strawberry`. |
| `fail_then_succeed` | Responds 503 to the first request for httpbin `/get` and leaves later ones alone. The page calls `/get` twice. | The first call's status is 503, the second's is 200. |

### `request/mock_delay` ★

A delayed mock, so the page shows its loading state.

- Record: decided (4)
- Evidence: CY
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `delayed_mock` | Responds to `api/v1/fruits` with the fruit mock after waiting one second. | The page shows `Loading...` while the mock is held, then `Mocked Fruit`. |

### `request/headers` ★

Add a bearer token to every API call, or remove or replace a header.

- Record: decided (5)
- Evidence: PW, CY, WD, SE
- Site: httpbin `/html`, `/headers`
- Note: headers the network stack owns cannot be removed or overridden, and which those are differs
  by browser (Firefox puts `Upgrade-Insecure-Requests` back). The tests use a header the page sets.

Each test registers a handler for `https://httpbin.org/headers` that settles nothing. Then the page
calls `/headers` with the header `X-App-Version: 1.0`, and the test reads the echo's `headers`.

| Test | Does | Asserts |
|---|---|---|
| `add_header` | Adds `Authorization: Bearer token-123`. | `Authorization` is `Bearer token-123`. |
| `remove_header` | Removes `X-App-Version`. | There is no `X-App-Version`. |
| `replace_header` | Sets `X-App-Version` to `2.0`. | `X-App-Version` is `2.0`. |

### `request/url` ★

Send requests to a different server, or add a query parameter.

- Record: decided (5)
- Evidence: WD, PW, SE
- Site: httpbin `/anything`

| Test | Does | Asserts |
|---|---|---|
| `rewrite_host` | Sends requests for `https://example.com/anything` to `https://httpbin.org/anything`, opens the `example.com` URL. | The page is httpbin's echo: its body parses as JSON and has `headers`. |
| `add_query_parameter` | Adds `debug=1` to the URL of `/anything`, opens `/anything`. | The echo's `args` is `{"debug": "1"}`. |

### `request/body` ★

Replace the body of a POST.

- Record: decided (5)
- Evidence: PW, WD, SE
- Site: httpbin `/forms/post`

| Test | Does | Asserts |
|---|---|---|
| `replace_body` | Replaces the body of the `POST /post` with `custname=Replaced`. Opens `/forms/post`, types `Original` in the customer name field, submits. | The echo's `form` is `{"custname": "Replaced"}`. |

### `request/inspect`

Read the headers of one request.

- Record: decided (3)
- Evidence: PW, CY
- Site: httpbin `/headers`
- Note: `Cookie` and other headers the network stack owns may be absent from what a handler sees.

| Test | Does | Asserts |
|---|---|---|
| `read_headers` | Registers a handler for `/headers` that copies the request's headers, opens `/headers`. | The copied `user-agent` equals the echo's `User-Agent`. |

### `request/mock_resource`

Swap a script, stylesheet or image for local content.

- Record: decided (4)
- Evidence: WD, PW
- Site: the-internet `/hovers`, the fruit app

| Test | Does | Asserts |
|---|---|---|
| `mock_stylesheet` | Responds to every `.css` request with `body { background-color: rgb(255, 0, 0) !important; }`, opens `/hovers`. | The computed background colour of `body` is `rgb(255, 0, 0)`. |
| `mock_script` | Responds to every `.js` request with `document.getElementById('root').textContent = 'mocked script';` as `text/javascript`, opens the fruit app. | `#root` is `mocked script`. |
| `mock_image` | Responds to every `.jpg` request with `cases/fixtures/logo.svg` as `image/svg+xml`, opens `/hovers`. | The first avatar image (`.figure img`) has a `naturalWidth` of 40. |

### `request/mock_document`

Answer the navigation itself with HTML.

- Record: decided (4)
- Evidence: PW
- Site: `https://example.com/`

| Test | Does | Asserts |
|---|---|---|
| `mock_document` | Responds to `https://example.com/` with `<h1>Mocked Page</h1>` as `text/html`, opens it. | The `h1` is `Mocked Page`. |

### `request/mock_redirect`

Answer with a 3xx to a new location.

- Record: decided (4)
- Evidence: CY, PW
- Site: `https://example.com/`, httpbin `/get`
- Note: browsers differ on following a mocked redirect.

| Test | Does | Asserts |
|---|---|---|
| `mock_redirect` | Responds to `https://example.com/` with 302 and `Location: https://httpbin.org/get`, opens it. | The page is the echo, and its `url` is `https://httpbin.org/get`. |

### `request/mock_cors`

Mock a cross-origin `fetch`, where the mock must carry CORS headers.

- Record: decided (4)
- Evidence: PW, CY
- Site: the fruit app, httpbin `/get`

Each test opens the fruit app, mocks `https://httpbin.org/get` with `{"mocked": true}`, and then the
page calls that URL, which is cross-origin for it.

| Test | Does | Asserts |
|---|---|---|
| `mock_with_cors_headers` | The mock has `Access-Control-Allow-Origin: *`. | The call's answer is the mock. |
| `mock_without_cors_headers` | The mock has no CORS header. | The call is rejected, unless the library adds the header to mocks itself, as Playwright does. |

### `request/hold`

Hold a real request so that cancelling can be tested while it is pending.

- Record: decided (5)
- Evidence: CY
- Site: none. It needs a page with a request the user can cancel.

### `request/method`

Change the method.

- Record: decided (5)
- Evidence: existing case only
- Site: httpbin `/anything`

| Test | Does | Asserts |
|---|---|---|
| `change_method` | Changes the method of the request for `/anything` to `POST`, opens `/anything`. | The echo's `method` is `POST`. |

### `request/cookies`

Add or drop a request cookie.

- Record: not defined. The record has no cookie API. The repo owner wants a handler to manage cookies
  with Selenium's existing cookie methods and objects.
- Evidence: owner request. Playwright ignores a `Cookie` header set in a route handler and offers the
  context's cookie store instead.
- Site: httpbin `/cookies`, which answers `{"cookies": {...}}` with the cookies it received

| Test | Does | Asserts |
|---|---|---|
| `add_cookie` | Adds the cookie `flavor=mint` to the request for `/cookies`, opens `/cookies`. | `cookies` is `{"flavor": "mint"}`. |
| `drop_cookie` | Opens `/cookies/set?flavor=vanilla`, which sets the cookie. Registers a handler that removes the cookie from the request for `/cookies`, opens `/cookies`. | `cookies` is `{}`. |

### `request/sources`

Requests that do not come from the page itself: an iframe, a popup, a `data:` URL.

- Record: decided (11)
- Evidence: CY, WD, PW, SE tests
- Site: the-internet `/nested_frames`, `/windows`
- Note: no public page has a worker or a service worker that makes its own requests, so those two
  have no test yet.

Each test registers an unscoped handler that records request URLs and settles nothing.

| Test | Does | Asserts |
|---|---|---|
| `iframe` | Opens `/nested_frames`. | The recorded URLs include `/frame_top` and `/frame_left`. |
| `popup` | Opens `/windows`, clicks `Click Here`. | The recorded URLs include `/windows/new`. |
| `data_url` | Opens `/windows`, then the page calls `data:text/plain,hello`. | The call's text is `hello`. Whether the `data:` URL was recorded, as the library behaves. |

### `request/redirected`

A request the server redirects: what the handler sees for each hop, and which changes carry over.

- Record: decided (3, 5)
- Evidence: SE 11129 (14 comments), PW
- Site: httpbin `/redirect/2`, which goes to `/relative-redirect/1` and then `/get`

| Test | Does | Asserts |
|---|---|---|
| `handler_sees_each_hop` | Registers a handler that records URLs, opens `/redirect/2`. | The page is the echo of `/get`. Which of the three URLs were recorded, as the library behaves. |
| `changes_carry_over` | Registers a handler that adds `X-Test: 1` to `/redirect/2` only, opens `/redirect/2`. | Whether the echo of `/get` has `X-Test`, as the library behaves. |

### `request/real_failure`

With a handler registered, a real failure still shows the browser's own error.

- Record: decided (5)
- Evidence: SE 13774
- Site: `http://nonexistent.invalid/`

| Test | Does | Asserts |
|---|---|---|
| `dns_failure` | Registers a handler that settles nothing, opens `http://nonexistent.invalid/`. | The navigation fails with the browser's name resolution error, not with a handler error. |

### `request/fail_reason`

Fail a request with one specific error, such as a timeout, a DNS failure or a refused connection.

- Record: not defined
- Evidence: PW, WD
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `fail_with_reason` | Fails `api/v1/fruits` with the library's "connection refused" reason, opens the fruit app. | The library's failed-request event for that URL reports that reason. |

## Request body capture

### `request_body/read` ★

Assert on the JSON the app posted.

- Record: decided (10)
- Evidence: CY, WD matchers, PW
- Site: httpbin `/post`

| Test | Does | Asserts |
|---|---|---|
| `read_json` | Registers a handler for `/post` that keeps the request body. The page calls `/post` with a `POST` of the JSON `{"name": "cherry"}`. | The kept body parses to `{"name": "cherry"}`. |

### `request_body/match` ★

Act only on requests whose body has a given value, such as a GraphQL operation.

- Record: decided (10, 4)
- Evidence: CY, WD
- Site: httpbin `/post`

| Test | Does | Asserts |
|---|---|---|
| `mock_by_operation` | Mocks `/post` with `{"data":{"user":"Mocked User"}}` only when the body's `operationName` is `GetUser`. The page posts `{"operationName": "GetUser"}`, then `{"operationName": "GetOrders"}`. | The first answer is the mock. The second is the echo, whose `json.operationName` is `GetOrders`. |

### `request_body/patch` ★

Change one field of a posted body and send it on.

- Record: decided (10, 5)
- Evidence: SE 11479, PW
- Site: httpbin `/post`

| Test | Does | Asserts |
|---|---|---|
| `patch_field` | Registers a handler for `/post` that reads the JSON body, sets `name` to `cherry pie` and stages it. The page posts `{"name": "cherry", "qty": 2}`. | The echo's `json` is `{"name": "cherry pie", "qty": 2}`. |

### `request_body/form`

Bodies from forms: urlencoded, and multipart with a file.

- Record: decided (10)
- Evidence: PW tests
- Site: httpbin `/forms/post`, the-internet `/upload`
- Note: in Playwright, Chromium leaves the file's content out of the multipart body a handler sees.
  Firefox includes it.

| Test | Does | Asserts |
|---|---|---|
| `urlencoded` | Registers a handler for `/post` that keeps the body. Opens `/forms/post`, types `Ada` in the customer name field, submits. | The kept body contains `custname=Ada`. |
| `multipart` | Registers a handler for `/upload` that keeps the body of the `POST`, since opening the page is a `GET` of the same URL. Opens `/upload`, chooses `cases/fixtures/upload.txt`, submits. | The kept body contains `filename="upload.txt"` and `hello upload`. |

### `request_body/binary`

A raw binary upload.

- Record: decided (10)
- Evidence: SE 14547, PW tests
- Site: httpbin `/post`

| Test | Does | Asserts |
|---|---|---|
| `binary_upload` | Registers a handler for `/post` that keeps the body. The page posts the four bytes `00 FF 10 80` as `application/octet-stream`. | The kept body is those four bytes. |

### `request_body/large`

A body over the size cap.

- Record: decided (10)
- Evidence: PW tests
- Site: none. Posting tens of megabytes to a public site is not something a test here should do.

## Responses

### `response/observe` ★

Read the status and headers of responses, and fail the test on any 404 or 5xx.

- Record: decided (3), by intercepting
- Evidence: WD, PW, CY
- Site: httpbin `/response-headers?X-Demo=1`, the-internet `/broken_images`

| Test | Does | Asserts |
|---|---|---|
| `status_and_headers` | Registers a response handler that records status and headers, opens `/response-headers?X-Demo=1`. | The recorded response has status 200 and `x-demo` `1`. |
| `collect_errors` | Registers a response handler that records every status of 400 or more, opens `/broken_images`. | The recorded responses include a 404 for `asdf.jpg` and one for `hjkl.jpg`. |

### `response/navigation_status` ★

The status of the page just navigated to.

- Record: decided (3)
- Evidence: SE 15844, WD
- Site: the-internet `/status_codes/404`, `/status_codes/200`

| Test | Does | Asserts |
|---|---|---|
| `navigation_status` | Opens `/status_codes/404`, then `/status_codes/200`, reading the status of each document response. | 404, then 200. |

### `response/headers` ★

Change a header on a real response, such as turning caching off.

- Record: decided (4, 5)
- Evidence: CY
- Site: httpbin `/cache/60`, which answers with `Cache-Control: public, max-age=60`

| Test | Does | Asserts |
|---|---|---|
| `disable_caching` | Sets `Cache-Control: no-store` on the response for `/cache/60`. The page calls `/cache/60` and reads the response's `cache-control` header. | It is `no-store`. |

### `response/status` ★

Change the status of a real response, alone or with a new body.

- Record: decided (4, 5)
- Evidence: SE 11332, 15422
- Site: httpbin `/get`, `/status/404`

| Test | Does | Asserts |
|---|---|---|
| `change_status` | Changes the status of the response for `/get` to 503. The page calls `/get`. | The call's status is 503. |
| `change_status_and_body` | Changes the response for `/status/404` to 200 with the body `{"found": true}`. The page calls `/status/404`. | The call's status is 200 and its JSON is `{"found": true}`. |

### `response/replace_body` ★

Replace the body of a real response wholesale.

- Record: decided (4)
- Evidence: PW, WD, SE
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `replace_body` | Replaces the body of the real response for `api/v1/fruits` with `[{"name":"Replaced Fruit","id":1}]`. | The page shows `Replaced Fruit` and not `Strawberry`. |

### `response/of_mock`

A mocked response is observed like a real one.

- Record: decided (3, 4)
- Evidence: PW tests
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `observe_mock` | Mocks `api/v1/fruits` with the fruit mock and the header `X-Mocked: true`, and records responses for the same URL. | The recorded response has status 200 and `x-mocked` `true`. |

### `response/redirect`

Observe a 3xx hop, and the redirect chain of a page load.

- Record: decided (3)
- Evidence: WD, PW
- Site: httpbin `/redirect/2`

| Test | Does | Asserts |
|---|---|---|
| `redirect_chain` | Records the status and URL of each document response, opens `/redirect/2`. | In order: 302 `/redirect/2`, 302 `/relative-redirect/1`, 200 `/get`. |

### `response/cookies`

A mock sets a cookie that the app then sends.

- Record: decided (4)
- Evidence: PW tests, CY
- Site: httpbin `/get`, `/cookies`

| Test | Does | Asserts |
|---|---|---|
| `mock_sets_cookie` | Mocks `/get` with `Set-Cookie: flavor=mocked; Path=/`. The page calls `/get`, then the test opens `/cookies`. | `cookies` has `"flavor": "mocked"`. |

### `observe/fetch_error` ★

Log every failed request with its error.

- Record: not defined
- Evidence: PW, CY
- Site: httpbin `/html`, `https://nonexistent.invalid/`

| Test | Does | Asserts |
|---|---|---|
| `log_failed_requests` | Subscribes to failed requests. Opens `/html`, then the page calls `https://nonexistent.invalid/`. | The failures include that URL with an error text that is not empty. |

### `observe/completed` ★

A diagnostic log of every exchange, to attach when a test fails.

- Record: not defined
- Evidence: SE 10248 (9 reactions), SE docs
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `exchange_log` | Subscribes to completed responses and records method, URL and status, opens the fruit app. | The log includes a `GET` of the page with 200 and a `GET` of `api/v1/fruits` with 200. |

## Response body capture

Reading and saving become possible in Selenium once it has response-completed observation with body
collection. Patching is different: by the time a response has completed it has been delivered, and at
the interception point the body does not exist yet.

### `response_body/read` ★

Capture what an API returned and assert on it.

- Record: not defined, needs response-completed observation
- Evidence: PW, CY, WD, SE 16514, 11872, 14542, 16261, 17419
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `read_json` | Captures the body of the response for `api/v1/fruits`. | It parses to a list that has an entry named `Strawberry`. |

### `response_body/save`

Save the bytes of a binary response.

- Record: not defined, needs response-completed observation
- Evidence: SE 11726
- Site: httpbin `/image/png`

| Test | Does | Asserts |
|---|---|---|
| `save_image` | Opens `/image/png`, captures the body of its response and writes it to a file. | The file starts with the PNG signature `89 50 4E 47`. |

### `response_body/patch` ★

Pass the real response through with part of its body changed.

- Record: not defined
- Evidence: PW, CY, WD guides
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `patch_field` | Takes the real response for `api/v1/fruits`, appends `{"name": "Loquat", "id": 100}`, and delivers it. | The page shows both `Strawberry` and `Loquat`. |

## Waits

None of these is defined, so no Selenium project has them.

### `wait/response` ★

Perform an action and get the response it triggers.

- Record: not defined
- Evidence: PW, CY, WD
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `wait_for_response` | Opens the fruit app while waiting for a response from `api/v1/fruits`. | The awaited response has status 200. |

### `wait/request`

Perform an action and get the request it triggers.

- Record: not defined
- Evidence: PW; existing case
- Site: httpbin `/forms/post`

| Test | Does | Asserts |
|---|---|---|
| `wait_for_request` | Opens `/forms/post`, submits the form while waiting for a request to `/post`. | The awaited request is a `POST`. |

### `wait/nth`

The nth call to an endpoint, or several calls in any order.

- Record: not defined
- Evidence: CY
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `third_call` | Waits for the third response from `api/v1/fruits`. Opens the fruit app and reloads it twice, each time after `Strawberry` is showing, so no call is cut off by the reload. | The wait resolves with status 200. Firefox reports this revalidated response as 304. |
| `several_in_any_order` | Opens the fruit app while waiting for both `api/v1/fruits` and the page's stylesheet. | Both waits resolve with status 200. |

### `wait/body_match`

The one request whose body has a given value.

- Record: not defined
- Evidence: CY
- Site: httpbin `/post`

| Test | Does | Asserts |
|---|---|---|
| `wait_for_operation` | The page posts `{"operationName": "GetUser"}` and `{"operationName": "GetOrders"}` to `/post`, while the test waits for the request whose body names `GetOrders`. | The awaited request's body names `GetOrders`. |

### `wait/finished`

The response body has fully arrived, not just the headers.

- Record: not defined
- Evidence: PW
- Site: httpbin `/drip?numbytes=5&duration=2`, which sends 5 bytes over 2 seconds

| Test | Does | Asserts |
|---|---|---|
| `wait_until_finished` | The page calls the drip URL, and the test waits for that response to finish. | Once the wait resolves, the response body is 5 bytes long. |

### `wait/idle`

Nothing is in flight.

- Record: not defined
- Evidence: WD, SE 14221, 11800
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `wait_for_idle` | Opens the fruit app and waits for the network to be idle. | Once the wait resolves, the page shows `Strawberry` with no further waiting. |

## Handler mechanics

Not user goals, but rules a user will run into. Each covers a clause of the record that no scenario
above reaches.

### `registration/remove` ★

Remove one handler, or clear a family, in the middle of a test.

- Record: decided (1)
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `remove_handler` | Mocks `api/v1/fruits`, opens the fruit app. Removes the mock by its handle, reloads. | The page shows `Mocked Fruit`, then `Strawberry`. |
| `clear_handlers` | Registers the mock and a second handler that fails every `.css` request. Opens the fruit app, clears the request handlers, reloads. | The page shows `Mocked Fruit`, then `Strawberry`. |
| `remove_while_in_flight` | Registers a mock that waits until the test has removed it before responding. Opens the fruit app, then reloads. | The first load still shows `Mocked Fruit`, since the event was already in flight. After the reload, `Strawberry`. |

### `patterns/forms` ★

The forms a URL pattern can take.

- Record: decided (2)
- Site: httpbin `/headers`, `/get`

Each test registers one handler that adds `X-Test: 1`, then opens `/headers` and `/get` and reads
whether each echo's `headers` has `X-Test`.

| Test | Does | Asserts |
|---|---|---|
| `string_pattern` | Pattern: the string `https://httpbin.org/headers`. | `/headers` has it. `/get` does not. |
| `component_pattern` | Pattern: components with hostname `httpbin.org` and pathname `/get`. | `/get` has it. `/headers` does not. |
| `mixed_list` | Patterns: both of the above in one list. | Both have it. |
| `narrow_in_callable` | Pattern: components with hostname `httpbin.org`. The callable adds the header only when the URL ends in `/get`. | `/get` has it. `/headers` does not. |
| `glob_forwarded` | Pattern: the string `https://httpbin.org/*`. | Neither has it. The string was sent as it is and matched literally. |

### `patterns/invalid`

An invalid pattern errors before anything is sent.

- Record: decided (2)
- Site: none needed

| Test | Does | Asserts |
|---|---|---|
| `invalid_pattern` | Registers a handler with the pattern string `http://[not a url`. | Registration raises in the binding. |

### `chain/accumulate` ★

Two handlers each change the same request.

- Record: decided (5)
- Site: httpbin `/headers`

| Test | Does | Asserts |
|---|---|---|
| `mutations_accumulate` | Registers one handler that adds `X-First: 1` and another that adds `X-Second: 2`, opens `/headers`. | The echo's `headers` has `X-First` `1` and `X-Second` `2`. |

### `chain/submit` ★

`submit` sends the request now and skips the handlers registered earlier.

- Record: decided (4)
- Site: httpbin `/headers`

| Test | Does | Asserts |
|---|---|---|
| `submit_skips_earlier_handlers` | Registers a handler that adds `X-First: 1`, then one that adds `X-Second: 2` and submits. Opens `/headers`. | The echo's `headers` has `X-Second` `2` and no `X-First`. |

### `chain/settle_twice`

A second disposition call in one handler raises.

- Record: decided (4)
- Site: the fruit app

| Test | Does | Asserts |
|---|---|---|
| `settle_twice` | Registers a handler that responds with the fruit mock and then calls fail, keeping the error. Opens the fruit app. | The second call raised. The page shows `Mocked Fruit`. |

### `chain/exception` ★

A handler that raises fails the request, later handlers do not run, and the error reaches the test.

- Record: decided (7)
- Site: httpbin `/html`, `/headers`

| Test | Does | Asserts |
|---|---|---|
| `handler_raises` | Opens `/html`. Registers a handler for `/headers` that records that it ran, then one that raises. The page calls `/headers`. | The call is rejected. The first handler did not run. The test receives the raised error. |

### `chain/original` ★

Read the unmodified request after another handler has staged a change.

- Record: decided (9)
- Site: httpbin `/headers`

| Test | Does | Asserts |
|---|---|---|
| `original_request` | Registers a handler that records whether the current request and the original request have `X-Test`, then one that adds `X-Test: 1`. Opens `/headers`. | The first handler saw `X-Test` on the current request and not on the original. The echo has `X-Test` `1`. |

### `request_body/opt_in`

The body is absent unless the handler opted in when it was registered.

- Record: decided (10)
- Site: httpbin `/post`

| Test | Does | Asserts |
|---|---|---|
| `without_opt_in` | Registers a handler for `/post` without body collection that reads the body. The page posts `{"name": "cherry"}`. | The handler got no body. |
| `with_opt_in` | The same with body collection declared. | The handler got `{"name": "cherry"}`. |

### `response/fail`

Fail a request at the response phase.

- Record: decided (4)
- Site: httpbin `/html`, `/get`

| Test | Does | Asserts |
|---|---|---|
| `fail_response` | Opens `/html`. Registers a response handler that fails `/get`. The page calls `/get`. | The call is rejected. |

### `scope/session` ★

An unscoped handler applies in a tab opened afterwards.

- Record: decided (11)
- Site: httpbin `/headers`

| Test | Does | Asserts |
|---|---|---|
| `tab_opened_later` | Registers an unscoped handler that adds `X-Test: 1`. Opens a new tab and opens `/headers` in it. | The echo in the new tab has `X-Test` `1`. |

### `scope/window` ★

A handler scoped to a background tab leaves the current tab alone.

- Record: decided (11)
- Site: httpbin `/headers`

| Test | Does | Asserts |
|---|---|---|
| `background_tab_only` | Opens a second tab and returns to the first. Registers a handler scoped to the second tab that adds `X-Test: 1`. Opens `/headers` in each. | The first tab's echo has no `X-Test`. The second tab's has `X-Test` `1`. |

### `scope/user_context`

A handler scoped to a user context covers the tabs opened in it later, and no others.

- Record: decided (11), blocked on [17681](https://github.com/SeleniumHQ/selenium/pull/17681)
- Site: httpbin `/headers`

| Test | Does | Asserts |
|---|---|---|
| `user_context_only` | Creates a user context and registers a handler scoped to it that adds `X-Test: 1`. Opens a tab in that context, and opens `/headers` in it and in the original tab. | The new context's echo has `X-Test` `1`. The original tab's has none. |

### `scope/both`

A window handle together with a user context is rejected.

- Record: decided (11)
- Site: none needed

| Test | Does | Asserts |
|---|---|---|
| `window_and_user_context` | Registers a handler passing both a window handle and a user context. | Registration raises in the binding. |

## Parked and out

Parked, because no evidence was found in any source: authentication on a subresource, delaying a real
response, request timing and sizes, listing past requests without having subscribed.

Out for now: extra headers, cache behavior and offline mode (commands, not handlers, and deferred in
Selenium), HAR, and WebSocket routing.
