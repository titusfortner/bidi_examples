from playwright.sync_api import Page, Route, expect

CALL_HTTPBIN = "fetch('https://httpbin.org/get').then(() => 'resolved', () => 'rejected')"


def test_block_host(page: Page):
    page.route("https://httpbin.org/**", lambda route: route.abort())

    page.goto("https://demo.playwright.dev/api-mocking/")
    result = page.evaluate(CALL_HTTPBIN)

    assert result == "rejected"
    expect(page.get_by_text("Strawberry")).to_be_visible()


def test_block_extension(page: Page):
    page.route("**/*.jpg", lambda route: route.abort())

    page.goto("https://the-internet.herokuapp.com/hovers")

    assert page.locator(".figure img").first.evaluate("image => image.naturalWidth") == 0


def test_block_resource_type(page: Page):
    def block_images(route: Route):
        if route.request.resource_type == "image":
            route.abort()
        else:
            route.fallback()

    page.route("**/*", block_images)

    page.goto("https://the-internet.herokuapp.com/hovers")

    assert page.locator(".figure img").first.evaluate("image => image.naturalWidth") == 0
