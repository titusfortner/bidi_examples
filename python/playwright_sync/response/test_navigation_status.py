from playwright.sync_api import Page


def test_navigation_status(page: Page):
    not_found = page.goto("https://the-internet.herokuapp.com/status_codes/404")
    found = page.goto("https://the-internet.herokuapp.com/status_codes/200")

    assert not_found.status == 404
    assert found.status == 200
