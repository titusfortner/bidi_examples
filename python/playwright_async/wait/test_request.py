from playwright.async_api import Page


async def test_wait_for_request(page: Page):
    await page.goto("https://httpbin.org/forms/post")

    async with page.expect_request("https://httpbin.org/post") as request:
        await page.get_by_role("button", name="Submit order").click()

    assert (await request.value).method == "POST"
