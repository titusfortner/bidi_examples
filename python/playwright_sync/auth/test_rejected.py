from playwright.sync_api import Browser


def test_wrong_credentials(browser: Browser):
    context = browser.new_context(http_credentials={"username": "admin", "password": "wrong"})
    page = context.new_page()

    response = page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations!" not in page.inner_text("body")
    assert response.status == 401
