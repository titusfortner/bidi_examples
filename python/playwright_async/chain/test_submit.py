import json

from playwright.async_api import Page


async def test_submit_skips_earlier_handlers(page: Page):
    await page.route(
        "https://httpbin.org/headers",
        lambda route: route.fallback(headers={**route.request.headers, "x-first": "1"}),
    )
    await page.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-second": "2"}),
    )

    await page.goto("https://httpbin.org/headers")
    echo = json.loads(await page.inner_text("body"))

    assert echo["headers"]["X-Second"] == "2"
    assert "X-First" not in echo["headers"]
