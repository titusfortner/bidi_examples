import json

from playwright.async_api import Page


async def test_change_method(page: Page):
    await page.route("https://httpbin.org/anything", lambda route: route.continue_(method="POST"))

    await page.goto("https://httpbin.org/anything")
    echo = json.loads(await page.inner_text("body"))

    assert echo["method"] == "POST"
