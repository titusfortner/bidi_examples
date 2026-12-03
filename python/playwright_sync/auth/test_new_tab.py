from playwright.sync_api import Browser


def test_tab_opened_later(browser: Browser):
    context = browser.new_context(http_credentials={"username": "admin", "password": "admin"})
    context.new_page()

    page = context.new_page()
    page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations!" in page.inner_text("body")
