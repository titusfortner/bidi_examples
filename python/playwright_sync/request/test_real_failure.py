import pytest
from playwright.sync_api import Error, Page


def test_dns_failure(page: Page):
    page.route("**/*", lambda route: route.continue_())

    with pytest.raises(Error, match="ERR_NAME_NOT_RESOLVED|NS_ERROR_UNKNOWN_HOST"):
        page.goto("http://nonexistent.invalid/")
