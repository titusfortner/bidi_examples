from playwright.sync_api import Browser


def test_credentials(browser: Browser):
    context = browser.new_context(http_credentials={"username": "admin", "password": "admin"})
    page = context.new_page()

    page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert "Congratulations! You must have the proper credentials." in page.inner_text("body")
