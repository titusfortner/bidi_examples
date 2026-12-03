import json
from urllib.parse import urlparse

from playwright.async_api import Page, Route


async def add_test_header(route: Route):
    await route.continue_(headers={**route.request.headers, "x-test": "1"})


async def test_string_pattern(page: Page):
    await page.route("https://httpbin.org/headers", add_test_header)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" not in get_echo["headers"]


async def test_component_pattern(page: Page):
    def httpbin_get(url: str):
        parts = urlparse(url)
        return parts.hostname == "httpbin.org" and parts.path == "/get"

    await page.route(httpbin_get, add_test_header)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in get_echo["headers"]
    assert "X-Test" not in headers_echo["headers"]


async def test_narrow_in_callable(page: Page):
    async def add_on_get(route: Route):
        if route.request.url.endswith("/get"):
            await add_test_header(route)
        else:
            await route.fallback()

    await page.route("https://httpbin.org/**", add_on_get)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in get_echo["headers"]
    assert "X-Test" not in headers_echo["headers"]


async def test_glob_forwarded(page: Page):
    await page.route("https://httpbin.org/*", add_test_header)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" in get_echo["headers"]


async def test_invalid_pattern(page: Page):
    matched = []

    async def record(route: Route):
        matched.append(route.request.url)
        await route.continue_()

    await page.route("http://[not a url", record)

    await page.goto("https://httpbin.org/html")

    assert matched == []
