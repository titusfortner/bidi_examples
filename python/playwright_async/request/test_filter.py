import json

from playwright.async_api import Page, Route


async def add_test_header(route: Route):
    await route.continue_(headers={**route.request.headers, "x-test": "1"})


async def test_one_url(page: Page):
    await page.route("https://httpbin.org/headers", add_test_header)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" not in get_echo["headers"]


async def test_several_urls(page: Page):
    await page.route("https://httpbin.org/{headers,get}", add_test_header)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/anything")
    anything_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" in get_echo["headers"]
    assert "X-Test" not in anything_echo["headers"]


async def test_whole_host(page: Page):
    await page.route("https://httpbin.org/**", add_test_header)

    await page.goto("https://httpbin.org/headers")
    headers_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/get")
    get_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in headers_echo["headers"]
    assert "X-Test" in get_echo["headers"]


async def test_path_prefix(page: Page):
    await page.route("https://httpbin.org/anything/api/**", add_test_header)

    await page.goto("https://httpbin.org/anything/api/users")
    api_echo = json.loads(await page.inner_text("body"))
    await page.goto("https://httpbin.org/anything/other")
    other_echo = json.loads(await page.inner_text("body"))

    assert "X-Test" in api_echo["headers"]
    assert "X-Test" not in other_echo["headers"]
