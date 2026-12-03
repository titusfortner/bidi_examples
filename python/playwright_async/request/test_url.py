import json

from playwright.async_api import Page


async def test_rewrite_host(page: Page):
    await page.route(
        "https://example.com/anything",
        lambda route: route.continue_(url="https://httpbin.org/anything"),
    )

    await page.goto("https://example.com/anything")
    echo = json.loads(await page.inner_text("body"))

    assert "headers" in echo


async def test_add_query_parameter(page: Page):
    await page.route("https://httpbin.org/anything", lambda route: route.continue_(url=route.request.url + "?debug=1"))

    await page.goto("https://httpbin.org/anything")
    echo = json.loads(await page.inner_text("body"))

    assert echo["args"] == {"debug": "1"}
