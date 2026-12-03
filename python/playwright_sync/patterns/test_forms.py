import json
from urllib.parse import urlparse

from playwright.sync_api import Page, Route


def add_test_header(route: Route):
    route.continue_(headers={**route.request.headers, "x-test": "1"})


def test_string_pattern(page: Page):
    page.route("https://httpbin.org/headers", add_test_header)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" not in get_echo["headers"]


def test_component_pattern(page: Page):
    def httpbin_get(url: str):
        parts = urlparse(url)
        return parts.hostname == "httpbin.org" and parts.path == "/get"

    page.route(httpbin_get, add_test_header)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in get_echo["headers"]
    assert "X-Test" not in headers_echo["headers"]


def test_narrow_in_callable(page: Page):
    def add_on_get(route: Route):
        if route.request.url.endswith("/get"):
            add_test_header(route)
        else:
            route.fallback()

    page.route("https://httpbin.org/**", add_on_get)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in get_echo["headers"]
    assert "X-Test" not in headers_echo["headers"]


def test_glob_forwarded(page: Page):
    page.route("https://httpbin.org/*", add_test_header)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" in get_echo["headers"]


def test_invalid_pattern(page: Page):
    matched = []

    def record(route: Route):
        matched.append(route.request.url)
        route.continue_()

    page.route("http://[not a url", record)

    page.goto("https://httpbin.org/html")

    assert matched == []
