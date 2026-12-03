from playwright.sync_api import Page, Route

CALL_GET = "fetch('/anything').then(response => response.json())"
CALL_POST = "fetch('/anything', {method: 'POST'}).then(response => response.json())"
CALL_MOCK_QUERY = "fetch('/anything?mock=1').then(response => response.json())"
CALL_WITH_HEADER = "fetch('/anything', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


def test_mock_get_only(page: Page):
    def mock_get(route: Route):
        if route.request.method == "GET":
            route.fulfill(json={"mocked": True})
        else:
            route.fallback()

    page.route("https://httpbin.org/anything*", mock_get)

    page.goto("https://httpbin.org/html")
    first = page.evaluate(CALL_GET)
    second = page.evaluate(CALL_POST)

    assert first == {"mocked": True}
    assert second["method"] == "POST"


def test_mock_by_query(page: Page):
    def mock_flagged(route: Route):
        if "mock=1" in route.request.url:
            route.fulfill(json={"mocked": True})
        else:
            route.fallback()

    page.route("https://httpbin.org/anything*", mock_flagged)

    page.goto("https://httpbin.org/html")
    first = page.evaluate(CALL_MOCK_QUERY)
    second = page.evaluate(CALL_GET)

    assert first == {"mocked": True}
    assert "url" in second


def test_mock_by_header(page: Page):
    def mock_versioned(route: Route):
        if route.request.headers.get("x-app-version") == "1.0":
            route.fulfill(json={"mocked": True})
        else:
            route.fallback()

    page.route("https://httpbin.org/anything*", mock_versioned)

    page.goto("https://httpbin.org/html")
    first = page.evaluate(CALL_WITH_HEADER)
    second = page.evaluate(CALL_GET)

    assert first == {"mocked": True}
    assert "url" in second
