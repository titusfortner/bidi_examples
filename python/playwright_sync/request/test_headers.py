from playwright.sync_api import Page, Route

CALL_HEADERS = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


def test_add_header(page: Page):
    def add_token(route: Route):
        route.continue_(headers={**route.request.headers, "authorization": "Bearer token-123"})

    page.route("https://httpbin.org/headers", add_token)

    page.goto("https://httpbin.org/html")
    headers = page.evaluate(CALL_HEADERS)["headers"]

    assert headers["Authorization"] == "Bearer token-123"


def test_remove_header(page: Page):
    def remove_version(route: Route):
        headers = route.request.headers
        del headers["x-app-version"]
        route.continue_(headers=headers)

    page.route("https://httpbin.org/headers", remove_version)

    page.goto("https://httpbin.org/html")
    headers = page.evaluate(CALL_HEADERS)["headers"]

    assert "X-App-Version" not in headers


def test_replace_header(page: Page):
    def replace_version(route: Route):
        route.continue_(headers={**route.request.headers, "x-app-version": "2.0"})

    page.route("https://httpbin.org/headers", replace_version)

    page.goto("https://httpbin.org/html")
    headers = page.evaluate(CALL_HEADERS)["headers"]

    assert headers["X-App-Version"] == "2.0"
