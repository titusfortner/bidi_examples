import os

import pytest
from playwright.sync_api import sync_playwright


@pytest.fixture
def browser():
    with sync_playwright() as playwright:
        browser_type = getattr(playwright, os.environ.get("BROWSER", "chromium"))
        browser = browser_type.launch(
            headless="HEADED" not in os.environ,
            firefox_user_prefs={"devtools.jsonview.enabled": False},
        )
        yield browser
        browser.close()


@pytest.fixture
def context(browser):
    context = browser.new_context()
    yield context
    context.close()


@pytest.fixture
def page(context):
    return context.new_page()
