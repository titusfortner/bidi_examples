import json

from playwright.async_api import BrowserContext, Page


async def test_background_tab_only(context: BrowserContext, page: Page):
    second = await context.new_page()
    await page.bring_to_front()
    await second.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    await page.goto("https://httpbin.org/headers")
    first_echo = json.loads(await page.inner_text("body"))
    await second.goto("https://httpbin.org/headers")
    second_echo = json.loads(await second.inner_text("body"))

    assert "X-Test" not in first_echo["headers"]
    assert second_echo["headers"]["X-Test"] == "1"


async def test_tab_opened_later(context: BrowserContext, page: Page):
    await context.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    new_tab = await context.new_page()
    await new_tab.goto("https://httpbin.org/headers")
    echo = json.loads(await new_tab.inner_text("body"))

    assert echo["headers"]["X-Test"] == "1"
