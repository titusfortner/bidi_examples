from playwright.async_api import Browser


async def test_origin_without_credentials(browser: Browser):
    context = await browser.new_context(
        http_credentials={"username": "admin", "password": "admin", "origin": "https://the-internet.herokuapp.com"}
    )
    page = await context.new_page()

    response = await page.goto("https://httpbin.org/basic-auth/alice/wonderland")

    assert response.status == 401
