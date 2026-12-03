import json

from playwright.sync_api import Page, Route


def add_test_header(route: Route):
    route.continue_(headers={**route.request.headers, "x-test": "1"})


def test_one_url(page: Page):
    page.route("https://httpbin.org/headers", add_test_header)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" not in get_echo["headers"]


def test_several_urls(page: Page):
    page.route("https://httpbin.org/{headers,get}", add_test_header)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/anything")
    anything_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" in get_echo["headers"]
    assert "X-Test" not in anything_echo["headers"]


def test_whole_host(page: Page):
    page.route("https://httpbin.org/**", add_test_header)

    page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/get")
    get_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" in get_echo["headers"]


def test_path_prefix(page: Page):
    page.route("https://httpbin.org/anything/api/**", add_test_header)

    page.goto("https://httpbin.org/anything/api/users")
    api_echo = json.loads(page.inner_text("body"))
    page.goto("https://httpbin.org/anything/other")
    other_echo = json.loads(page.inner_text("body"))

    assert "X-Test" in api_echo["headers"]
    assert "X-Test" not in other_echo["headers"]
