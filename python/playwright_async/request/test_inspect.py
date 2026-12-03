import json

from playwright.async_api import Page, Route


async def test_read_headers(page: Page):
    copied = {}

    async def copy_headers(route: Route):
        copied.update(route.request.headers)
        await route.continue_()

    await page.route("https://httpbin.org/headers", copy_headers)

    await page.goto("https://httpbin.org/headers")
    echo = json.loads(await page.inner_text("body"))

    assert copied["user-agent"] == echo["headers"]["User-Agent"]
