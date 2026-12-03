from pathlib import Path

from playwright.async_api import Page, expect

LOGO_FILE = Path(__file__).parents[3] / "cases" / "fixtures" / "logo.svg"


async def test_mock_stylesheet(page: Page):
    await page.route(
        "**/*.css",
        lambda route: route.fulfill(
            body="body { background-color: rgb(255, 0, 0) !important; }",
            content_type="text/css",
        ),
    )

    await page.goto("https://the-internet.herokuapp.com/hovers")

    assert await page.evaluate("getComputedStyle(document.body).backgroundColor") == "rgb(255, 0, 0)"


async def test_mock_script(page: Page):
    await page.route(
        "**/*.js",
        lambda route: route.fulfill(
            body="document.getElementById('root').textContent = 'mocked script';",
            content_type="text/javascript",
        ),
    )

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.locator("#root")).to_have_text("mocked script")


async def test_mock_image(page: Page):
    await page.route("**/*.jpg", lambda route: route.fulfill(path=LOGO_FILE, content_type="image/svg+xml"))

    await page.goto("https://the-internet.herokuapp.com/hovers")

    assert await page.locator(".figure img").first.evaluate("image => image.naturalWidth") == 40


async def test_mock_document(page: Page):
    await page.route(
        "https://example.com/",
        lambda route: route.fulfill(body="<h1>Mocked Page</h1>", content_type="text/html"),
    )

    await page.goto("https://example.com/")

    assert await page.inner_text("h1") == "Mocked Page"
