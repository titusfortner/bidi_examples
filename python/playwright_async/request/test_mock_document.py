from playwright.async_api import Page


async def test_mock_document(page: Page):
    await page.route(
        "https://example.com/",
        lambda route: route.fulfill(body="<h1>Mocked Page</h1>", content_type="text/html"),
    )

    await page.goto("https://example.com/")

    assert await page.inner_text("h1") == "Mocked Page"
