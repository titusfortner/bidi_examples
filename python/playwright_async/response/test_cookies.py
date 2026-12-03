import json

from playwright.async_api import Page

CALL_GET = "fetch('/get').then(response => response.status)"


async def test_mock_sets_cookie(page: Page):
    await page.route(
        "https://httpbin.org/get",
        lambda route: route.fulfill(json={}, headers={"Set-Cookie": "flavor=mocked; Path=/"}),
    )

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_GET)
    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"]["flavor"] == "mocked"
