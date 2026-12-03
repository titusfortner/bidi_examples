import json

from playwright.async_api import Page, Route


async def test_original_request(page: Page):
    seen = {}

    async def record(route: Route):
        seen["current"] = route.request.headers.get("x-test")
        await route.fallback()

    await page.route("https://httpbin.org/headers", record)
    await page.route(
        "https://httpbin.org/headers",
        lambda route: route.fallback(headers={**route.request.headers, "x-test": "1"}),
    )

    await page.goto("https://httpbin.org/headers")
    echo = json.loads(await page.inner_text("body"))

    assert seen["current"] == "1"
    assert echo["headers"]["X-Test"] == "1"
