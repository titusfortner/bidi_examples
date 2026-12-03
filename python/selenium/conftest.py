import os

import pytest
from selenium import webdriver


@pytest.fixture
def driver():
    browser = os.environ.get("BROWSER", "chrome")

    options = getattr(webdriver, f"{browser.capitalize()}Options")()
    options.enable_bidi = True
    if "HEADED" not in os.environ:
        options.add_argument("-headless" if browser == "firefox" else "--headless=new")
    if browser == "firefox":
        options.set_preference("devtools.jsonview.enabled", False)

    driver = getattr(webdriver, browser.capitalize())(options=options)

    yield driver

    driver.quit()
