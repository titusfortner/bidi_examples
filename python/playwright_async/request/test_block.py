from playwright.async_api import Page, Route, expect

CALL_HTTPBIN = "fetch('https://httpbin.org/get').then(() => 'resolved', () => 'rejected')"


async def test_block_host(page: Page):
    await page.route("https://httpbin.org/**", lambda route: route.abort())

    await page.goto("https://demo.playwright.dev/api-mocking/")
    result = await page.evaluate(CALL_HTTPBIN)

    assert result == "rejected"
    await expect(page.get_by_text("Strawberry")).to_be_visible()


async def test_block_extension(page: Page):
    await page.route("**/*.jpg", lambda route: route.abort())

    await page.goto("https://the-internet.herokuapp.com/hovers")

    assert await page.locator(".figure img").first.evaluate("image => image.naturalWidth") == 0


async def test_block_resource_type(page: Page):
    async def block_images(route: Route):
        if route.request.resource_type == "image":
            await route.abort()
        else:
            await route.fallback()

    await page.route("**/*", block_images)

    await page.goto("https://the-internet.herokuapp.com/hovers")

    assert await page.locator(".figure img").first.evaluate("image => image.naturalWidth") == 0
