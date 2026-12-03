from playwright.async_api import Page


async def test_navigation_status(page: Page):
    not_found = await page.goto("https://the-internet.herokuapp.com/status_codes/404")
    found = await page.goto("https://the-internet.herokuapp.com/status_codes/200")

    assert not_found.status == 404
    assert found.status == 200
