from playwright.async_api import Browser


async def test_credentials(browser: Browser):
    context = await browser.new_context(http_credentials={"username": "admin", "password": "admin"})
    page = await context.new_page()

    await page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations! You must have the proper credentials." in await page.inner_text("body")
