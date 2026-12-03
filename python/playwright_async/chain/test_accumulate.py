import json

from playwright.async_api import Page


async def test_mutations_accumulate(page: Page):
    await page.route(
        "https://httpbin.org/headers",
        lambda route: route.fallback(headers={**route.request.headers, "x-first": "1"}),
    )
    await page.route(
        "https://httpbin.org/headers",
        lambda route: route.fallback(headers={**route.request.headers, "x-second": "2"}),
    )

    await page.goto("https://httpbin.org/headers")
    echo = json.loads(await page.inner_text("body"))

    assert echo["headers"]["X-First"] == "1"
    assert echo["headers"]["X-Second"] == "2"
