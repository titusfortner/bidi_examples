import json

from playwright.async_api import Page


async def test_replace_body(page: Page):
    await page.route("https://httpbin.org/post", lambda route: route.continue_(post_data="custname=Replaced"))

    await page.goto("https://httpbin.org/forms/post")
    await page.fill("input[name=custname]", "Original")
    await page.get_by_role("button", name="Submit order").click()
    await page.wait_for_url("https://httpbin.org/post")
    echo = json.loads(await page.inner_text("body"))

    assert echo["form"] == {"custname": "Replaced"}
