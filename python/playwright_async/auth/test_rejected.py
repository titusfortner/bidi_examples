from playwright.async_api import Browser


async def test_wrong_credentials(browser: Browser):
    context = await browser.new_context(http_credentials={"username": "admin", "password": "wrong"})
    page = await context.new_page()

    response = await page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations!" not in await page.inner_text("body")
    assert response.status == 401
