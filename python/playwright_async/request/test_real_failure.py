import pytest
from playwright.async_api import Error, Page


async def test_dns_failure(page: Page):
    await page.route("**/*", lambda route: route.continue_())

    with pytest.raises(Error, match="ERR_NAME_NOT_RESOLVED|NS_ERROR_UNKNOWN_HOST"):
        await page.goto("http://nonexistent.invalid/")
