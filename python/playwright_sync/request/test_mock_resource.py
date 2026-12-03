from pathlib import Path

from playwright.sync_api import Page, expect

LOGO_FILE = Path(__file__).parents[3] / "cases" / "fixtures" / "logo.svg"


def test_mock_stylesheet(page: Page):
    page.route(
        "**/*.css",
        lambda route: route.fulfill(
            body="body { background-color: rgb(255, 0, 0) !important; }",
            content_type="text/css",
        ),
    )

    page.goto("https://the-internet.herokuapp.com/hovers")

    assert page.evaluate("getComputedStyle(document.body).backgroundColor") == "rgb(255, 0, 0)"


def test_mock_script(page: Page):
    page.route(
        "**/*.js",
        lambda route: route.fulfill(
            body="document.getElementById('root').textContent = 'mocked script';",
            content_type="text/javascript",
        ),
    )

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.locator("#root")).to_have_text("mocked script")


def test_mock_image(page: Page):
    page.route("**/*.jpg", lambda route: route.fulfill(path=LOGO_FILE, content_type="image/svg+xml"))

    page.goto("https://the-internet.herokuapp.com/hovers")

    assert page.locator(".figure img").first.evaluate("image => image.naturalWidth") == 40


def test_mock_document(page: Page):
    page.route(
        "https://example.com/",
        lambda route: route.fulfill(body="<h1>Mocked Page</h1>", content_type="text/html"),
    )

    page.goto("https://example.com/")

    assert page.inner_text("h1") == "Mocked Page"
