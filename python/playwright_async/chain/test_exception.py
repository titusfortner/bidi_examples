import pytest
from playwright.async_api import Page, Route

CALL_HEADERS = (
    "Promise.race([fetch('/headers').then(() => 'resolved', () => 'rejected'), "
    "new Promise(resolve => setTimeout(() => resolve('pending'), 2000))])"
)


async def test_handler_raises(page: Page):
    ran = []

    async def record(route: Route):
        ran.append(route.request.url)
        await route.continue_()

    async def fail(route: Route):
        raise RuntimeError("handler failed")

    await page.goto("https://httpbin.org/html")
    await page.route("https://httpbin.org/headers", record)
    await page.route("https://httpbin.org/headers", fail)

    result = await page.evaluate(CALL_HEADERS)

    assert result == "pending"
    assert ran == []
    with pytest.raises(RuntimeError, match="handler failed"):
        await page.title()
