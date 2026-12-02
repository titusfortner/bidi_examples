# Network scenarios

The source of truth for the network examples in this repo. Each scenario has a stable id. File and
test names in every library derive from the id and from the test names listed under it, so
`request/headers` with test `add_header` becomes `request/test_headers.py::test_add_header`,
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
- **Fixture** is the page or endpoint on the local fixture server. `BASE` is the first origin and
  `OTHER` the second (see [Fixtures](#fixtures)).
- Each row of the test table is one test: what it does beyond opening the fixture, and the assertion
  that proves it worked. Assertions read what the page rendered or what the server saw, never a
  browser's JSON viewer.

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
| [`request/cookies`](#requestcookies) | decided (5) | |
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

75 scenarios, 39 in the first pass. 63 are decided and 12 are not defined.

Decision 6 is exercised by `request/mock_override`. Decision 8 (return values are ignored) has no
scenario of its own; `request/headers` shows it in the languages where a lambda returns implicitly.

## Fixtures

Everything runs against the local fixture server in `server/`. It listens on two ports, so there are
two origins with identical routes:

- `BASE`, the site under test. Default `http://localhost:8100`.
- `OTHER`, a second origin that plays the third-party host, the staging server and the cross-origin
  API. Default `http://localhost:8101`.

### What the server saw

- `GET /log` returns a JSON array with one entry per request the server has received on either port,
  oldest first: `{ "method", "url", "path", "host", "headers", "body", "bodyLength", "bodySha256",
  "status" }`. `url` is the path with its query, `host` is the `Host` header, header names are lower
  case, `status` is what the server answered. Filter with `?path=/api/items`, `?method=POST` and
  `?host=localhost:8101`. Requests to `/log` are not recorded.
- `DELETE /log` empties the log and resets the server's counters.
- Tests read the log from the test process with the language's own HTTP client, not through the
  browser, so no handler under test touches it.

### What the page rendered

Pages that make requests share one convention: `#status` is `loading` while a request is pending,
`loaded` once it has a response of any status, and `error` when the request failed at the network
level. `#http-status` holds the status code of the last response.

| Route | What it is | Elements |
|---|---|---|
| `/echo` (any method) | Shows the request the server received for this navigation. | `#method`, `#url` (path and query), `#host`, one `#header-<name>` per request header (lower case name), `#body`, `#body-length`, `#body-sha256`. For form posts also `#field-<name>` per field and `#file-<name>` (file name), `#file-<name>-size` per uploaded file. |
| `/fetch` | A page that makes one API call on load and shows what the server received. Sends `X-App-Version: 1.0`. Query: `url` (default `/api/echo`), `method` (default `GET`), `body`, `type` (content type, default `text/plain`). | `#status`, `#http-status`, `#response` (raw response text), and when the response is an echo, the same elements as `/echo`. |
| `/items` | A small app. On load it gets `/api/items` (sending `X-App-Version: 1.0`) and lists the names. It also loads `/static/style.css`, `/static/widget.js`, `/static/logo.png` and the third-party `OTHER/static/tracker.js`. Query: `api` (collection URL, default `/api/items`), `category` (passed on to the API), `retries` (retry a 503 up to this many times). | `#status`, `#http-status`, `#error` (`HTTP <code>` for an error status, `Network error` for a failed request), `#items li`, `#served-by` (the `X-Served-By` response header), `#attempts` (GETs sent so far), `#refresh` (button, gets the list again), `#name` and `#add` (posts `{"name": ...}` as JSON), `#added` (`<id>: <name>` from the POST response), `#add-status` (its status code, or `error`), `#swatch` (background `rgb(0, 128, 0)` from the stylesheet), `#widget` (`widget loaded`, or `widget blocked`), `#logo-size` (`20x10`, or `blocked`), `#tracker` (`tracker loaded`, or `tracker blocked`). |
| `/graphql` | On load posts two operations, `GetUser` and `GetOrders`, to `/api/graphql`. | `#status`, `#user` (`Ada Lovelace`), `#orders li` (`order 1001`, `order 1002`). |
| `/form` | Two forms that post to `/echo`. | urlencoded: `#name`, `#comment`, `#submit`. multipart: `#description`, `#file`, `#upload`. |
| `/upload` | Posts raw bytes to `/api/echo`. Query: `size` (bytes for the large body, default `12000000`). | `#file` and `#send` (the chosen file as `application/octet-stream`), `#send-large` (`size` bytes of `a`), `#status`, `#http-status`, `#body-length`, `#body-sha256`. |
| `/cache` | Loads a cacheable resource on demand. | `#load` (button, gets `/api/cached`), `#value` (the hit number the server returned), `#loads` (times the button has finished). |
| `/opener` | Opens a second window. Query: `url` (default `/echo`). | `#link` (opens `url` in a new tab), `#open` (button, `window.open(url)`). |
| `/frames` | Makes the same call from four places. | `#page-result` (`/api/echo?from=page`), `#frame` (iframe at `/frame`, whose `#frame-result` is `/api/echo?from=iframe`), `#worker-result` (`/api/echo?from=worker`, made by `/static/worker.js`), `#data-result` (a `data:` URL, `from data url`), `#status`. Each result holds the response text. |
| `/sw/` | Registers the service worker `/sw/worker.js`, then gets `/sw/data`, which the worker answers. The worker also calls `/api/echo?from=service-worker` itself. | `#status`, `#sw-result` (`from service worker`; the server's own answer is `from server`). |
| `/pending` | A request the user can cancel. Query: `delay` (default `5000`). | `#start` (gets `/api/slow?delay=...`), `#cancel`, `#status` (`idle`, `loading`, `loaded`, `cancelled`, `error`). |
| `/stream` | A response whose body arrives slowly. | `#load` (gets `/api/drip`), `#status` (`idle`, `loading`, `headers` once headers arrive, `loaded` once the body is read), `#text` (the body). |
| `/busy` | On load starts `count` requests (query, default `5`) to `/api/slow`, 200 ms apart. | `#started`, `#finished`, `#status` (`loaded` once all have finished). |
| `/broken` | A page with failures: an image at `/static/missing.png` (404), a call to `/api/items?status=500`, and a call to `/disconnect`. | `#status`, `#api-result` (`HTTP 500`), `#disconnect-result` (`Network error`). |
| `/status/<code>` | A page answered with that status. | `#status-code`. |
| `/cookies/set?<name>=<value>` | Sets each query pair as a cookie. `/cookies/clear` expires every cookie sent. | `#cookie-<name>`. |

### Endpoints

| Route | Answers |
|---|---|
| `GET /api/items` | 200 `{"items":[{"id":1,"name":"apple","category":"fruit"},{"id":2,"name":"banana","category":"fruit"},{"id":3,"name":"carrot","category":"vegetable"}]}` with `X-Served-By: fixture-server`. `?category=` filters. |
| `POST /api/items` | 201 with the posted JSON plus `"id": 4`. 400 if the body is not JSON. |
| `/api/echo` (any method) | The request as JSON: `{ "method", "url", "host", "headers", "body", "bodyLength", "bodySha256", "fields", "files" }`. |
| `POST /api/graphql` | By `operationName`: `GetUser` gives `{"data":{"user":{"id":1,"name":"Ada Lovelace"}}}`, `GetOrders` gives `{"data":{"orders":[{"id":1001},{"id":1002}]}}`, anything else `{"errors":[...]}`. |
| `GET /api/flaky?key=<k>&failures=<n>` | 503 for the first `n` calls with that key, then the items. |
| `GET /api/slow?delay=<ms>` | 200 `{"delay": ms}` after the delay (default 2000). |
| `GET /api/drip?chunks=<n>&interval=<ms>` | Headers at once, then `chunk 1` to `chunk n` on separate lines, one per interval (default 5 chunks, 200 ms). |
| `GET /api/cached` | 200 `{"hit": n}` with `Cache-Control: max-age=3600`, where `n` counts the times the server was actually asked. |
| any other `/api/...` | 404 `{"error":"not found"}`. |
| every `/api/...` | Sends `Access-Control-Allow-Origin: *` and answers `OPTIONS` preflights. `?status=<code>` forces that status with `{"error":"forced <code>"}`. `?delay=<ms>` delays the answer. |
| `/static/style.css`, `/static/widget.js`, `/static/logo.png`, `/static/tracker.js`, `/static/worker.js` | The assets `/items` and `/frames` load. `logo.png` is a 20 by 10 PNG. Any other `/static/...` is a 404. |
| `/redirect/<n>` | 302 to `/redirect/<n-1>`, and `/redirect/0` to the target. Query: `to` (target, default `/echo`), `status` (default 302). |
| `/disconnect` | Closes the connection without answering. |
| `/auth/basic` | Basic challenge, realm `Fixture`. On `BASE` it accepts `alice` / `wonderland`, on `OTHER` it accepts `bob` / `builder`. Success is a page with `#message` `Authenticated as <user>`. The 401 body is a page with `#message` `Unauthorized`. |
| `/auth/admin` | Basic challenge, realm `Admin`, accepts `admin` / `hunter2` on both origins. Same pages. |
| `/auth/digest` | Digest challenge (MD5, `qop=auth`), realm `Fixture Digest`, accepts `alice` / `wonderland`. Same pages. |
| `/auth/ntlm`, `/auth/negotiate` | Send a `WWW-Authenticate: NTLM` or `Negotiate` challenge and always answer 401. The server cannot complete either handshake. |
| proxy requests | A request in proxy form (`GET http://proxied.test/echo`) on either port needs `Proxy-Authorization` for `proxy` / `proxy-secret`, otherwise 407 with realm `Fixture Proxy`. With it, the path is served by this server whatever the host. `CONNECT` is refused. |

### Files for tests

In `cases/fixtures/`, for tests that answer from or upload a local file:

- `items.json`: `{"items":[{"id":201,"name":"fixture apple"},{"id":202,"name":"fixture banana"}]}`
- `logo.svg`: a 40 by 40 image
- `upload.txt`: the text `hello upload`
- `bytes.bin`: 256 bytes, values 0 to 255

Where a test needs an inline mock body it uses `{"items":[{"id":101,"name":"mocked"}]}` unless the row
says otherwise.

## Authentication

Bearer tokens are a request header scenario, covered by `request/headers`.

### `auth/credentials` ★

One username and password for the whole session.

- Record: decided (3)
- Evidence: PW, WD, CY, SE docs
- Fixture: `/auth/basic`

| Test | Does | Asserts |
|---|---|---|
| `credentials` | Registers `alice` / `wonderland`, opens `/auth/basic`. | `#message` is `Authenticated as alice`. |

### `auth/by_origin` ★

Different credentials for different sites, and a site with none is not answered.

- Record: decided (2, 3)
- Evidence: PW, SE 12115
- Fixture: `/auth/basic` on `BASE` and on `OTHER`

| Test | Does | Asserts |
|---|---|---|
| `credentials_per_origin` | Registers `alice` for `BASE` and `bob` for `OTHER`, opens `/auth/basic` on each. | `#message` is `Authenticated as alice` on `BASE` and `Authenticated as bob` on `OTHER`. |
| `origin_without_credentials` | Registers `alice` for `BASE` only, then requests `OTHER/auth/basic`. | The log for `/auth/basic` on `OTHER` has no entry with an `authorization` header. |

### `auth/rejected` ★

The credentials are wrong, and the test can tell that the login failed.

- Record: decided (3)
- Evidence: SE 15844 (30 comments), PW
- Fixture: `/auth/basic`

| Test | Does | Asserts |
|---|---|---|
| `wrong_credentials` | Registers `alice` / `wrong`, opens `/auth/basic`. | The page is not the authenticated page: `#message` is `Unauthorized`, or the navigation reports 401. The log for `/auth/basic` has an entry with an `authorization` header and status 401, and none with status 200. |

### `auth/cancel` ★

Cancel the challenge and assert the unauthorized result.

- Record: decided (3)
- Evidence: SE docs and tests
- Fixture: `/auth/basic`

| Test | Does | Asserts |
|---|---|---|
| `cancel` | Registers a handler that cancels, opens `/auth/basic`. | `#message` is `Unauthorized`. The log for `/auth/basic` has no entry with an `authorization` header. |

### `auth/per_challenge` ★

A callable chooses the credentials for each challenge.

- Record: decided (3)
- Evidence: rec
- Fixture: `/auth/basic`, `/auth/admin`

| Test | Does | Asserts |
|---|---|---|
| `credentials_by_url` | Registers a callable that answers `alice` for `/auth/basic`, `admin` for `/auth/admin` and cancels anything else. Opens both. | `#message` is `Authenticated as alice`, then `Authenticated as admin`. |

### `auth/unanswered`

A handler looks at the challenge and settles nothing.

- Record: decided (5)
- Evidence: SE docs in every language
- Fixture: `/auth/basic`

| Test | Does | Asserts |
|---|---|---|
| `unanswered` | Registers a handler that only records the challenge URL, then requests `/auth/basic`. | The handler recorded `/auth/basic`. The log for `/auth/basic` has no entry with an `authorization` header. |

### `auth/change`

Change or remove credentials in the middle of a session.

- Record: decided (1)
- Evidence: PW
- Fixture: `/auth/basic`, `/auth/admin`
- Note: browsers cache accepted credentials per origin and realm, so each step uses a realm that has
  not been answered yet.

| Test | Does | Asserts |
|---|---|---|
| `change_credentials` | Registers `alice`, opens `/auth/basic`. Removes that registration, registers `admin` / `hunter2`, opens `/auth/admin`. | `#message` is `Authenticated as alice`, then `Authenticated as admin`. |
| `remove_credentials` | Registers a callable that answers both realms, opens `/auth/basic`. Removes it, then requests `/auth/admin`. | `#message` is `Authenticated as alice` first. The log for `/auth/admin` has no entry with an `authorization` header. |

### `auth/new_tab`

Credentials apply in a tab opened later, or in one tab only.

- Record: decided (11)
- Evidence: SE 14062; narrowing to one tab is rec only
- Fixture: `/opener`, `/auth/basic`, `/auth/admin`

| Test | Does | Asserts |
|---|---|---|
| `tab_opened_later` | Registers `alice`, opens `/opener?url=/auth/basic`, clicks `#link`, switches to the new tab. | In the new tab `#message` is `Authenticated as alice`. |
| `one_tab_only` | Opens two tabs. Registers a callable that answers both realms, scoped to the first tab. The first tab opens `/auth/basic`, the second requests `/auth/admin`. | First tab: `#message` is `Authenticated as alice`. The log for `/auth/admin` has no entry with an `authorization` header. |

### `auth/exception`

The handler raises: the challenge is cancelled and the error reaches the test.

- Record: decided (7)
- Evidence: rec
- Fixture: `/auth/basic`

| Test | Does | Asserts |
|---|---|---|
| `handler_raises` | Registers a handler that raises, opens `/auth/basic`. | `#message` is `Unauthorized`. The test receives the raised error. A later navigation to `/echo` still works. |

### `auth/schemes`

Challenges that are not Basic: Digest, NTLM, Negotiate.

- Record: decided (3)
- Evidence: SE docs, SE 11216
- Fixture: `/auth/digest`, `/auth/ntlm`, `/auth/negotiate`
- Note: the fixture completes Digest only. For NTLM and Negotiate it sends the challenge and never
  accepts, so those tests show whether the handler is consulted at all.

| Test | Does | Asserts |
|---|---|---|
| `digest` | Registers `alice` / `wonderland`, opens `/auth/digest`. | `#message` is `Authenticated as alice`. |
| `ntlm` | Registers a handler that records the challenge and cancels, requests `/auth/ntlm`. | Whether the handler was called, as the library behaves. `#message` is `Unauthorized`. |
| `negotiate` | The same against `/auth/negotiate`. | The same. |

### `auth/proxy`

A proxy asks for credentials with a 407.

- Record: decided (3)
- Evidence: SE 7911, 13461
- Fixture: the fixture server as an HTTP proxy
- Note: the browser is started with its HTTP proxy set to the host and port of `OTHER`. Browsers do
  not proxy `localhost`, so the page is requested by the made-up host `proxied.test`.

| Test | Does | Asserts |
|---|---|---|
| `proxy_credentials` | Registers `proxy` / `proxy-secret`, opens `http://proxied.test/echo`. | `#host` is `proxied.test`. The log entry for it has a `proxy-authorization` header. |

## Requests

### `request/spy` ★

Assert that an endpoint was called: at least once, exactly N times, never, and with a given header.

- Record: decided (3, 5), by intercepting
- Evidence: WD matchers, CY
- Fixture: `/items`

Each test registers a handler that records the requests for `/api/items` and settles nothing.

| Test | Does | Asserts |
|---|---|---|
| `called` | Opens `/items`. | At least one `GET /api/items` was recorded. |
| `called_times` | Opens `/items`, clicks `#refresh` twice, waiting for `#status` `loaded` each time. | Exactly 3 `GET /api/items` were recorded. |
| `never_called` | Opens `/items` and does not add an item. | No `POST /api/items` was recorded. |
| `called_with_header` | Opens `/items`. | A recorded request has the header `x-app-version` with value `1.0`. |

### `request/log` ★

Record every request without slowing the traffic down.

- Record: decided (3, 5), by intercepting
- Evidence: PW, WD, SE 10248
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `log_requests` | Registers a handler that records the method and URL of every request, opens `/items`. | The recorded URLs include `BASE/items`, `BASE/static/style.css`, `BASE/static/widget.js`, `BASE/static/logo.png`, `BASE/api/items` and `OTHER/static/tracker.js`. `#status` is `loaded`. |

### `request/block` ★

Block a third-party host, or block by file extension or resource type.

- Record: decided (2, 4)
- Evidence: PW, WD
- Fixture: `/items`
- Note: where the event carries no resource type, `block_resource_type` matches the request header
  `Sec-Fetch-Dest: image`.

| Test | Does | Asserts |
|---|---|---|
| `block_host` | Fails every request to `OTHER`, opens `/items`. | `#tracker` is `tracker blocked`. `#widget` is `widget loaded`. The log has no `/static/tracker.js`. |
| `block_extension` | Fails every request whose path ends in `.png`. | `#logo-size` is `blocked`. `#widget` is `widget loaded`. |
| `block_resource_type` | Fails every image request. | `#logo-size` is `blocked`. `#widget` is `widget loaded`. |

### `request/mock_json` ★

Respond with a status, headers and JSON, inline or from a fixture file.

- Record: decided (4)
- Evidence: PW, WD, CY
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `mock_inline` | Responds to `/api/items` with 200, `Content-Type: application/json`, `X-Served-By: mock` and the inline mock body. | `#items li` is `mocked`. `#served-by` is `mock`. The log has no `GET /api/items`. |
| `mock_from_file` | Responds with the content of `cases/fixtures/items.json`. | `#items li` is `fixture apple`, `fixture banana`. |

### `request/mock_error` ★

Respond with a 500 and assert the app's error state.

- Record: decided (4)
- Evidence: CY, PW
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `mock_server_error` | Responds to `/api/items` with 500 and `{"error":"mocked failure"}`. | `#status` is `loaded`, `#http-status` is `500`, `#error` is `HTTP 500`. |

### `request/fail` ★

A network failure, which the app sees differently from a 500.

- Record: decided (4)
- Evidence: CY, PW, WD
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `fail_request` | Fails `/api/items`. | `#status` is `error`, `#error` is `Network error`. |

### `request/mock_override` ★

A default mock from setup, overridden in one test.

- Record: decided (6)
- Evidence: CY, WD
- Fixture: `/items`

Setup shared by both tests registers a mock of `/api/items` with one item named `default`.

| Test | Does | Asserts |
|---|---|---|
| `default_mock` | Opens `/items`. | `#items li` is `default`. |
| `override_mock` | Registers a second mock with one item named `override`, opens `/items`. | `#items li` is `override`. |

### `request/mock_when` ★

Mock only some of the requests to a URL: the GET but not the POST, or only those with a given query
or header.

- Record: decided (2, 4), with the condition in the callable
- Evidence: CY, WD, PW
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `mock_get_only` | Mocks `/api/items` when the method is `GET`. Opens `/items`, types `cherry` in `#name`, clicks `#add`. | `#items li` is `mocked`. `#added` is `4: cherry`. The log for `/api/items` has the `POST` and no `GET`. |
| `mock_by_query` | Mocks `/api/items` when the query has `category=vegetable`. Opens `/items?category=vegetable`, then `/items`. | First `#items li` is `mocked`, then `apple`, `banana`, `carrot`. |
| `mock_by_header` | Mocks `/api/items` when the request has `X-App-Version: 1.0`. Opens `/items`, then navigates straight to `/api/items`. | `#items li` is `mocked`. The direct navigation shows the real JSON, which contains `carrot`. |

### `request/mock_times` ★

The first call is mocked and later calls are real, or a 503 is followed by a 200 to exercise retry
logic.

- Record: decided (1, 4)
- Evidence: CY, WD
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `mock_first_call` | Mocks the first `GET /api/items` only. Opens `/items`, then clicks `#refresh`. | `#items li` is `mocked`, then `apple`, `banana`, `carrot`. |
| `fail_then_succeed` | Responds 503 to the first `GET /api/items` and leaves later ones alone. Opens `/items?retries=1`. | `#attempts` is `2`. `#items li` is `apple`, `banana`, `carrot`. |

### `request/mock_delay` ★

A delayed mock, so the page shows its loading state.

- Record: decided (4)
- Evidence: CY
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `delayed_mock` | Mocks `/api/items` after waiting one second. | `#status` is `loading` while the mock is held, then `loaded` with `#items li` `mocked`. |

### `request/headers` ★

Add a bearer token to every API call, or remove or replace a header the app sends.

- Record: decided (5)
- Evidence: PW, CY, WD, SE
- Fixture: `/fetch`
- Note: headers the network stack owns cannot be overridden, so the tests use an application header.

Each handler is registered for `/api/echo` only and settles nothing.

| Test | Does | Asserts |
|---|---|---|
| `add_header` | Adds `Authorization: Bearer token-123`. | `#header-authorization` is `Bearer token-123`. |
| `remove_header` | Removes `X-App-Version`. | There is no `#header-x-app-version`. |
| `replace_header` | Sets `X-App-Version` to `2.0`. | `#header-x-app-version` is `2.0`. |

### `request/url` ★

Send API calls to a staging server, or add a query parameter.

- Record: decided (5)
- Evidence: WD, PW, SE
- Fixture: `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `rewrite_host` | Sends `BASE/api/echo` to `OTHER/api/echo`. | `#host` is the host and port of `OTHER`. |
| `add_query_parameter` | Adds `debug=1` to the URL of `/api/echo`. | `#url` is `/api/echo?debug=1`. |

### `request/body` ★

Replace the body of a POST.

- Record: decided (5)
- Evidence: PW, WD, SE
- Fixture: `/fetch?method=POST&body=original`

| Test | Does | Asserts |
|---|---|---|
| `replace_body` | Replaces the body of the `POST /api/echo` with `replaced`. | `#body` is `replaced`. `#body-length` is `8`. |

### `request/inspect`

Read the headers of one request.

- Record: decided (3)
- Evidence: PW, CY
- Fixture: `/fetch`
- Note: `Cookie` and other headers the network stack owns may be absent from what a handler sees.

| Test | Does | Asserts |
|---|---|---|
| `read_headers` | Registers a handler for `/api/echo` that copies the request's headers. | The copied `x-app-version` is `1.0` and `user-agent` is not empty. |

### `request/mock_resource`

Swap a script, stylesheet or image for local content.

- Record: decided (4)
- Evidence: WD, PW
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `mock_stylesheet` | Responds to `/static/style.css` with `#swatch { background-color: rgb(255, 0, 0); }`. | The computed background colour of `#swatch` is `rgb(255, 0, 0)`. |
| `mock_script` | Responds to `/static/widget.js` with `document.getElementById('widget').textContent = 'mocked widget';`. | `#widget` is `mocked widget`. |
| `mock_image` | Responds to `/static/logo.png` with `cases/fixtures/logo.svg` as `image/svg+xml`. | `#logo-size` is `40x40`. |

### `request/mock_document`

Answer the navigation itself with HTML.

- Record: decided (4)
- Evidence: PW
- Fixture: `/echo`

| Test | Does | Asserts |
|---|---|---|
| `mock_document` | Responds to `/echo` with `<h1 id="mocked">mocked page</h1>` as `text/html`, opens `/echo`. | `#mocked` is `mocked page`. The log has no `/echo`. |

### `request/mock_redirect`

Answer with a 3xx to a new location.

- Record: decided (4)
- Evidence: CY, PW
- Fixture: `/status/404`, `/echo`
- Note: browsers differ on following a mocked redirect.

| Test | Does | Asserts |
|---|---|---|
| `mock_redirect` | Responds to `/status/404` with 302 and `Location: /echo?redirected=1`, opens `/status/404`. | `#url` is `/echo?redirected=1`. |

### `request/mock_cors`

Mock a cross-origin `fetch`, where the mock must carry CORS headers.

- Record: decided (4)
- Evidence: PW, CY
- Fixture: `/items?api=OTHER/api/items`
- Note: the page's `X-App-Version` header makes the browser send an `OPTIONS` preflight first. The
  tests mock the `GET` only and let the preflight reach the server.

| Test | Does | Asserts |
|---|---|---|
| `mock_with_cors_headers` | Mocks `GET OTHER/api/items` with `Access-Control-Allow-Origin: *`. | `#items li` is `mocked`. |
| `mock_without_cors_headers` | The same mock without that header. | `#status` is `error`, `#error` is `Network error`. |

### `request/hold`

Hold a real request so that cancelling can be tested while it is pending.

- Record: decided (5)
- Evidence: CY
- Fixture: `/pending`

| Test | Does | Asserts |
|---|---|---|
| `hold_and_cancel` | Registers a handler that holds `/api/slow` until the test releases it. Clicks `#start`, then `#cancel`, then releases. | `#status` is `loading` while held and `cancelled` after the click. |

### `request/method`

Change the method.

- Record: decided (5)
- Evidence: existing case only
- Fixture: `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `change_method` | Changes the `GET /api/echo` to `POST`. | `#method` is `POST`. |

### `request/cookies`

Add or drop a request cookie.

- Record: decided (5)
- Evidence: none; Playwright forbids it
- Fixture: `/cookies/set`, `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `add_cookie` | Adds the cookie `flavor=mint` to `/api/echo`. | `#header-cookie` contains `flavor=mint`. |
| `drop_cookie` | Opens `/cookies/set?flavor=vanilla`, then removes the cookie from `/api/echo` and opens `/fetch`. | `#header-cookie` is absent or does not contain `flavor`. |

### `request/sources`

Requests that do not come from the page itself: an iframe, a popup, a worker, a `data:` URL, and
requests a service worker answers.

- Record: decided (11)
- Evidence: CY, WD, PW, SE tests
- Fixture: `/frames`, `/opener`, `/sw/`

Each test registers an unscoped handler that records request URLs and settles nothing.

| Test | Does | Asserts |
|---|---|---|
| `iframe_and_worker` | Opens `/frames`. | The recorded URLs include `/api/echo?from=page`, `/api/echo?from=iframe` and `/api/echo?from=worker`. |
| `popup` | Opens `/opener`, clicks `#open`. | The recorded URLs include `/echo`, requested by the popup. |
| `data_url` | Opens `/frames`. | `#data-result` is `from data url`. Whether the `data:` URL was recorded, as the library behaves. |
| `service_worker` | Opens `/sw/`. | `#sw-result` is `from service worker`. The recorded URLs include `/api/echo?from=service-worker`. Whether `/sw/data` was recorded, as the library behaves. |

### `request/redirected`

A request the server redirects: what the handler sees for each hop, and which changes carry over.

- Record: decided (3, 5)
- Evidence: SE 11129 (14 comments), PW
- Fixture: `/redirect/2`

| Test | Does | Asserts |
|---|---|---|
| `handler_sees_each_hop` | Registers a handler that records URLs, opens `/redirect/2`. | Which of `/redirect/2`, `/redirect/1`, `/redirect/0` and `/echo` were recorded, as the library behaves. `#url` is `/echo`. |
| `changes_carry_over` | Registers a handler that adds `X-Test: 1` to `/redirect/2` only, opens `/redirect/2`. | The log entry for `/redirect/2` has `x-test`. Whether the later hops have it (`#header-x-test`), as the library behaves. |

### `request/real_failure`

With a handler registered, a real failure still shows the browser's own error.

- Record: decided (5)
- Evidence: SE 13774
- Fixture: none, then `/echo`

| Test | Does | Asserts |
|---|---|---|
| `dns_failure` | Registers a handler that settles nothing, opens `http://nonexistent.invalid/`. | The navigation fails with the browser's name resolution error, not with a handler error. Opening `/echo` afterwards works. |

### `request/fail_reason`

Fail a request with one specific error, such as a timeout, a DNS failure or a refused connection.

- Record: not defined
- Evidence: PW, WD
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `fail_with_reason` | Fails `/api/items` with the library's "connection refused" reason. | `#error` is `Network error`. The library's failed-request event reports that reason. |

## Request body capture

### `request_body/read` ★

Assert on the JSON the app posted.

- Record: decided (10)
- Evidence: CY, WD matchers, PW
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `read_json` | Registers a handler for `/api/items` that keeps the request body. Types `cherry` in `#name`, clicks `#add`. | The body of the `POST` parses to `{"name": "cherry"}`. `#added` is `4: cherry`. |

### `request_body/match` ★

Act only on requests whose body has a given value, such as a GraphQL operation.

- Record: decided (10, 4)
- Evidence: CY, WD
- Fixture: `/graphql`

| Test | Does | Asserts |
|---|---|---|
| `mock_by_operation` | Mocks `/api/graphql` only when the body's `operationName` is `GetUser`, with `{"data":{"user":{"id":1,"name":"Mocked User"}}}`. | `#user` is `Mocked User`. `#orders li` is `order 1001`, `order 1002`. |

### `request_body/patch` ★

Change one field of a posted body and send it on.

- Record: decided (10, 5)
- Evidence: SE 11479, PW
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `patch_field` | Registers a handler that reads the JSON body of `POST /api/items`, sets `name` to `cherry pie` and stages it. Types `cherry`, clicks `#add`. | `#added` is `4: cherry pie`. |

### `request_body/form`

Bodies from forms: urlencoded, and multipart with a file.

- Record: decided (10)
- Evidence: PW tests
- Fixture: `/form`
- Note: Playwright cannot capture multipart bodies outside Firefox.

| Test | Does | Asserts |
|---|---|---|
| `urlencoded` | Registers a handler for `/echo` that keeps the body. Fills `#name` with `Ada` and `#comment` with `hello world`, clicks `#submit`. | The captured body is `name=Ada&comment=hello+world`. `#field-name` is `Ada`. |
| `multipart` | Chooses `cases/fixtures/upload.txt` in `#file`, fills `#description` with `notes`, clicks `#upload`. | The captured body contains `filename="upload.txt"` and `hello upload`. `#file-file` is `upload.txt`. |

### `request_body/binary`

A raw file upload.

- Record: decided (10)
- Evidence: SE 14547, PW tests
- Fixture: `/upload`

| Test | Does | Asserts |
|---|---|---|
| `binary_upload` | Registers a handler for `/api/echo` that keeps the body. Chooses `cases/fixtures/bytes.bin` in `#file`, clicks `#send`. | The captured body is the file's 256 bytes. `#body-length` is `256`. |

### `request_body/large`

A body over the size cap.

- Record: decided (10)
- Evidence: PW tests
- Fixture: `/upload`

| Test | Does | Asserts |
|---|---|---|
| `over_the_cap` | Registers a handler for `/api/echo` that asks for the body. Clicks `#send-large`. | What the handler gets for the body (absent, truncated or an error), as the library behaves. The upload still arrives: `#body-length` is `12000000`. |

## Responses

### `response/observe` ★

Read the status and headers of responses, and fail the test on any 404 or 5xx.

- Record: decided (3), by intercepting
- Evidence: WD, PW, CY
- Fixture: `/items`, `/broken`

| Test | Does | Asserts |
|---|---|---|
| `status_and_headers` | Registers a response handler that records status and headers, opens `/items`. | The response for `/api/items` has status 200, `content-type` `application/json` and `x-served-by` `fixture-server`. |
| `collect_errors` | Registers a response handler that records every status of 400 or more, opens `/broken`. | Exactly two were recorded: 404 for `/static/missing.png` and 500 for `/api/items?status=500`. |

### `response/navigation_status` ★

The status of the page just navigated to.

- Record: decided (3)
- Evidence: SE 15844, WD
- Fixture: `/status/404`, `/echo`

| Test | Does | Asserts |
|---|---|---|
| `navigation_status` | Opens `/status/404`, then `/echo`, reading the status of each document response. | 404, then 200. |

### `response/headers` ★

Change a header on a real response, such as turning caching off.

- Record: decided (4, 5)
- Evidence: CY
- Fixture: `/cache`

| Test | Does | Asserts |
|---|---|---|
| `disable_caching` | Sets `Cache-Control: no-store` on the response for `/api/cached`. Clicks `#load` twice, waiting for `#loads` each time. | `#value` is `1`, then `2`: the second load went back to the server. |

### `response/status` ★

Change the status of a real response, alone or with a new body.

- Record: decided (4, 5)
- Evidence: SE 11332, 15422
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `change_status` | Changes the status of the response for `/api/items` to 503. | `#http-status` is `503`, `#error` is `HTTP 503`. |
| `change_status_and_body` | Opens `/items?api=/api/missing`, which really answers 404, and changes the response to 200 with the inline mock body. | `#http-status` is `200`. `#items li` is `mocked`. |

### `response/replace_body` ★

Replace the body of a real response wholesale.

- Record: decided (4)
- Evidence: PW, WD, SE
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `replace_body` | Replaces the body of the response for `/api/items` with `{"items":[{"id":101,"name":"replaced"}]}`. | `#items li` is `replaced`. The log has the `GET /api/items`, since the request did reach the server. |

### `response/of_mock`

A mocked response is observed like a real one.

- Record: decided (3, 4)
- Evidence: PW tests
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `observe_mock` | Mocks `/api/items` with `X-Served-By: mock`, and records responses for the same URL. | The recorded response has status 200 and `x-served-by` `mock`. |

### `response/redirect`

Observe a 3xx hop, and the redirect chain of a page load.

- Record: decided (3)
- Evidence: WD, PW
- Fixture: `/redirect/2`

| Test | Does | Asserts |
|---|---|---|
| `redirect_chain` | Records the status and URL of each response, opens `/redirect/2`. | In order: 302 `/redirect/2`, 302 `/redirect/1`, 302 `/redirect/0`, 200 `/echo`. |

### `response/cookies`

A mock sets a cookie that the app then sends.

- Record: decided (4)
- Evidence: PW tests, CY
- Fixture: `/items`, `/echo`

| Test | Does | Asserts |
|---|---|---|
| `mock_sets_cookie` | Mocks `/api/items` with `Set-Cookie: flavor=mocked; Path=/`, opens `/items`, then `/echo`. | `#header-cookie` contains `flavor=mocked`. |

### `observe/fetch_error` ★

Log every failed request with its error.

- Record: not defined
- Evidence: PW, CY
- Fixture: `/broken`

| Test | Does | Asserts |
|---|---|---|
| `log_failed_requests` | Subscribes to failed requests, opens `/broken`. | The failures include `/disconnect` with an error text that is not empty. The 404 and the 500 are not among them. |

### `observe/completed` ★

A diagnostic log of every exchange, to attach when a test fails.

- Record: not defined
- Evidence: SE 10248 (9 reactions), SE docs
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `exchange_log` | Subscribes to completed responses and records method, URL and status, opens `/items`. | The log includes `GET BASE/items 200`, `GET BASE/api/items 200` and `GET BASE/static/logo.png 200`. |

## Response body capture

Reading and saving become possible in Selenium once it has response-completed observation with body
collection. Patching is different: by the time a response has completed it has been delivered, and at
the interception point the body does not exist yet.

### `response_body/read` ★

Capture what an API returned and assert on it.

- Record: not defined, needs response-completed observation
- Evidence: PW, CY, WD, SE 16514, 11872, 14542, 16261, 17419
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `read_json` | Captures the body of the response for `/api/items`. | It parses to three items named `apple`, `banana`, `carrot`. |

### `response_body/save`

Save the bytes of a binary response.

- Record: not defined, needs response-completed observation
- Evidence: SE 11726
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `save_image` | Captures the body of the response for `/static/logo.png` and writes it to a file. | The file starts with the PNG signature `89 50 4E 47` and equals the bytes of `BASE/static/logo.png` fetched by the test process. |

### `response_body/patch` ★

Pass the real response through with part of its body changed.

- Record: not defined
- Evidence: PW, CY, WD guides
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `patch_field` | Takes the real response for `/api/items`, renames the first item to `patched apple`, and delivers it. | `#items li` is `patched apple`, `banana`, `carrot`. |

## Waits

None of these is defined, so no Selenium project has them.

### `wait/response` ★

Perform an action and get the response it triggers.

- Record: not defined
- Evidence: PW, CY, WD
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `wait_for_response` | Opens `/items`, then clicks `#refresh` while waiting for a response from `/api/items`. | The awaited response has status 200 and its URL ends in `/api/items`. |

### `wait/request`

Perform an action and get the request it triggers.

- Record: not defined
- Evidence: PW; existing case
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `wait_for_request` | Types `cherry`, clicks `#add` while waiting for a request to `/api/items`. | The awaited request is a `POST`. |

### `wait/nth`

The nth call to an endpoint, or several calls in any order.

- Record: not defined
- Evidence: CY
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `third_call` | Opens `/items`, clicks `#refresh` twice, waiting for the third response from `/api/items`. | The wait resolves with status 200 after `#attempts` is `3`. |
| `several_in_any_order` | Opens `/items` while waiting for both `/api/items` and `/static/logo.png`. | Both waits resolve with status 200. |

### `wait/body_match`

The one request whose body has a given value.

- Record: not defined
- Evidence: CY
- Fixture: `/graphql`

| Test | Does | Asserts |
|---|---|---|
| `wait_for_operation` | Opens `/graphql` while waiting for the request to `/api/graphql` whose body has `operationName` `GetOrders`. | The awaited request's body names `GetOrders`, and its response has two orders. |

### `wait/finished`

The response body has fully arrived, not just the headers.

- Record: not defined
- Evidence: PW
- Fixture: `/stream`

| Test | Does | Asserts |
|---|---|---|
| `wait_until_finished` | Clicks `#load` and waits for the response from `/api/drip` to finish. | Once the wait resolves, the response body ends with `chunk 5`. |

### `wait/idle`

Nothing is in flight.

- Record: not defined
- Evidence: WD, SE 14221, 11800
- Fixture: `/busy`

| Test | Does | Asserts |
|---|---|---|
| `wait_for_idle` | Opens `/busy` and waits for the network to be idle. | Once the wait resolves, `#finished` is `5`. |

## Handler mechanics

Not user goals, but rules a user will run into. Each covers a clause of the record that no scenario
above reaches.

### `registration/remove` ★

Remove one handler, or clear a family, in the middle of a test.

- Record: decided (1)
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `remove_handler` | Mocks `/api/items`, opens `/items`. Removes the mock by its handle, clicks `#refresh`. | `#items li` is `mocked`, then `apple`, `banana`, `carrot`. |
| `clear_handlers` | Registers the mock and a second handler that fails `/static/logo.png`. Opens `/items`, clears the request handlers, opens `/items` again. | First `mocked` and `#logo-size` `blocked`. Then `apple`, `banana`, `carrot` and `#logo-size` `20x10`. |
| `remove_while_in_flight` | Registers a mock that waits until the test has removed it before responding. Opens `/items`, then clicks `#refresh`. | The first load still gets `mocked`, since the event was already in flight. After the refresh, `apple`, `banana`, `carrot`. |

### `patterns/forms` ★

The forms a URL pattern can take.

- Record: decided (2)
- Fixture: `/items`

Each test registers one handler that fails what it matches.

| Test | Does | Asserts |
|---|---|---|
| `string_pattern` | Pattern: the string `BASE/static/logo.png`. | `#logo-size` is `blocked`. `#tracker` is `tracker loaded`. |
| `component_pattern` | Pattern: components with the hostname and port of `OTHER`. | `#tracker` is `tracker blocked`. `#logo-size` is `20x10`. |
| `mixed_list` | Patterns: both of the above in one list. | `#logo-size` is `blocked` and `#tracker` is `tracker blocked`. `#widget` is `widget loaded`. |
| `narrow_in_callable` | Pattern: components with pathname `/api/items`. The callable fails only a `POST`. Types `cherry`, clicks `#add`. | `#items li` is `apple`, `banana`, `carrot`. `#add-status` is `error`. |
| `glob_forwarded` | Pattern: the string `BASE/static/*`. | Nothing is blocked: `#logo-size` is `20x10` and `#widget` is `widget loaded`. The string was sent as it is and matched literally. |

### `patterns/invalid`

An invalid pattern errors before anything is sent.

- Record: decided (2)
- Fixture: none

| Test | Does | Asserts |
|---|---|---|
| `invalid_pattern` | Registers a handler with the pattern string `http://[not a url`. | Registration raises in the binding. No handler is registered. |

### `chain/accumulate` ★

Two handlers each change the same request.

- Record: decided (5)
- Fixture: `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `mutations_accumulate` | Registers one handler that adds `X-First: 1` and another that adds `X-Second: 2`, both for `/api/echo`. | `#header-x-first` is `1` and `#header-x-second` is `2`. |

### `chain/submit` ★

`submit` sends the request now and skips the handlers registered earlier.

- Record: decided (4)
- Fixture: `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `submit_skips_earlier_handlers` | Registers a handler that adds `X-First: 1`, then one that adds `X-Second: 2` and submits. | `#header-x-second` is `2`. There is no `#header-x-first`. |

### `chain/settle_twice`

A second disposition call in one handler raises.

- Record: decided (4)
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `settle_twice` | Registers a handler that responds with the inline mock and then calls fail, keeping the error. | The second call raised. `#items li` is `mocked`. |

### `chain/exception` ★

A handler that raises fails the request, later handlers do not run, and the error reaches the test.

- Record: decided (7)
- Fixture: `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `handler_raises` | Registers a handler that adds `X-First: 1`, then one that raises. Opens `/fetch`. | `#status` is `error`. The log has no `/api/echo`. The test receives the raised error. Opening `/echo` afterwards works. |

### `chain/original` ★

Read the unmodified request after another handler has staged a change.

- Record: decided (9)
- Fixture: `/fetch`

| Test | Does | Asserts |
|---|---|---|
| `original_request` | Registers a handler that records both the current and the original `X-App-Version`, then one that sets it to `2.0`. | The first handler saw `2.0` as current and `1.0` as original. `#header-x-app-version` is `2.0`. |

### `request_body/opt_in`

The body is absent unless the handler opted in when it was registered.

- Record: decided (10)
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `without_opt_in` | Registers a handler for `/api/items` without body collection that reads the body. Types `cherry`, clicks `#add`. | The handler got no body. `#added` is `4: cherry`. |
| `with_opt_in` | The same with body collection declared. | The handler got `{"name":"cherry"}`. |

### `response/fail`

Fail a request at the response phase.

- Record: decided (4)
- Fixture: `/items`

| Test | Does | Asserts |
|---|---|---|
| `fail_response` | Registers a response handler that fails `/api/items`. | `#status` is `error`, `#error` is `Network error`. The log has the `GET /api/items`. |

### `scope/session` ★

An unscoped handler applies in a tab opened afterwards.

- Record: decided (11)
- Fixture: `/opener`

| Test | Does | Asserts |
|---|---|---|
| `tab_opened_later` | Registers an unscoped handler that adds `X-Test: 1`. Opens `/opener`, clicks `#link`, switches to the new tab. | In the new tab `#header-x-test` is `1`. |

### `scope/window` ★

A handler scoped to a background tab leaves the current tab alone.

- Record: decided (11)
- Fixture: `/echo`

| Test | Does | Asserts |
|---|---|---|
| `background_tab_only` | Opens a second tab and returns to the first. Registers a handler scoped to the second tab that adds `X-Test: 1`. Opens `/echo` in each. | The first tab has no `#header-x-test`. In the second tab it is `1`. |

### `scope/user_context`

A handler scoped to a user context covers the tabs opened in it later, and no others.

- Record: decided (11), blocked on [17681](https://github.com/SeleniumHQ/selenium/pull/17681)
- Fixture: `/echo`

| Test | Does | Asserts |
|---|---|---|
| `user_context_only` | Creates a user context and registers a handler scoped to it that adds `X-Test: 1`. Opens a tab in that context and opens `/echo` in it and in the original tab. | The new context's tab has `#header-x-test` `1`. The original tab has none. |

### `scope/both`

A window handle together with a user context is rejected.

- Record: decided (11)
- Fixture: none

| Test | Does | Asserts |
|---|---|---|
| `window_and_user_context` | Registers a handler passing both a window handle and a user context. | Registration raises in the binding. |

## Parked and out

Parked, because no evidence was found in any source: authentication on a subresource, delaying a real
response, request timing and sizes, listing past requests without having subscribed.

Out for now: extra headers, cache behavior and offline mode (commands, not handlers, and deferred in
Selenium), HAR, and WebSocket routing.
