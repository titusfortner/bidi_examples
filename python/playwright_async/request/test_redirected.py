import json

from playwright.async_api import Page, Route


async def test_handler_sees_each_hop(page: Page):
    urls = []

    async def record(route: Route):
        urls.append(route.request.url)
        await route.fallback()

    await page.route("https://httpbin.org/**", record)

    await page.goto("https://httpbin.org/redirect/2")
    echo = json.loads(await page.inner_text("body"))

    assert echo["url"] == "https://httpbin.org/get"
    assert urls == ["https://httpbin.org/redirect/2"]


async def test_changes_carry_over(page: Page):
    await page.route(
        "https://httpbin.org/redirect/2",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    await page.goto("https://httpbin.org/redirect/2")
    echo = json.loads(await page.inner_text("body"))

    assert echo["headers"]["X-Test"] == "1"
