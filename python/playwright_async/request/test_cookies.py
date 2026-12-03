import json

from playwright.async_api import BrowserContext, Page, Route


async def test_add_cookie(page: Page):
    await page.route(
        "https://httpbin.org/cookies",
        lambda route: route.continue_(headers={**route.request.headers, "cookie": "flavor=mint"}),
    )

    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"] == {}


async def test_drop_cookie(page: Page):
    async def drop_cookie(route: Route):
        headers = {name: value for name, value in route.request.headers.items() if name != "cookie"}
        await route.continue_(headers=headers)

    await page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    await page.route("https://httpbin.org/cookies", drop_cookie)

    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "vanilla"}


async def test_add_cookie_through_context(context: BrowserContext, page: Page):
    await context.add_cookies([{"name": "flavor", "value": "mint", "url": "https://httpbin.org/cookies"}])

    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "mint"}


async def test_drop_cookie_through_context(context: BrowserContext, page: Page):
    await page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    await context.clear_cookies(name="flavor")

    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"] == {}


async def test_add_cookie_in_handler(context: BrowserContext, page: Page):
    async def add_cookie(route: Route):
        await context.add_cookies([{"name": "flavor", "value": "mint", "url": "https://httpbin.org/cookies"}])
        await route.continue_()

    await page.route("https://httpbin.org/cookies", add_cookie)

    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "mint"}


async def test_drop_cookie_in_handler(context: BrowserContext, page: Page):
    async def drop_cookie(route: Route):
        await context.clear_cookies(name="flavor")
        await route.continue_()

    await page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    await page.route("https://httpbin.org/cookies", drop_cookie)

    await page.goto("https://httpbin.org/cookies")
    echo = json.loads(await page.inner_text("body"))

    assert echo["cookies"] == {}
