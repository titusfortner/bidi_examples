from playwright.async_api import Browser


async def test_tab_opened_later(browser: Browser):
    context = await browser.new_context(http_credentials={"username": "admin", "password": "admin"})
    await context.new_page()

    page = await context.new_page()
    await page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations!" in await page.inner_text("body")
