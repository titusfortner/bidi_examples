from playwright.sync_api import Browser, Page


def test_wrong_credentials(browser: Browser):
    context = browser.new_context(http_credentials={"username": "admin", "password": "wrong"})
    page = context.new_page()

    response = page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations!" not in page.inner_text("body")
    assert response.status == 401


def test_cancel(page: Page):
    page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert page.inner_text("body") == "Not authorized"
