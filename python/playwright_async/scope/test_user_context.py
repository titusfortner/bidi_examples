import json

from playwright.async_api import Browser, Page


async def test_user_context_only(browser: Browser, page: Page):
    user_context = await browser.new_context()
    await user_context.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    new_tab = await user_context.new_page()
    await new_tab.goto("https://httpbin.org/headers")
    new_echo = json.loads(await new_tab.inner_text("body"))
    await page.goto("https://httpbin.org/headers")
    original_echo = json.loads(await page.inner_text("body"))

    assert new_echo["headers"]["X-Test"] == "1"
    assert "X-Test" not in original_echo["headers"]
