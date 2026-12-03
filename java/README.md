# Java BiDi Examples

Java projects for the scenarios in [cases/network.md](../cases/network.md), for both Playwright and
Selenium. See the [root README](../README.md) for what the repo is for.

## Current Implementation Status

Working with current API:

* Basic Auth support
* Logging Requests
* Modifying header, post, url

Needs Fixing:

* HttpRequest does not support modifying method
* Intercept is currently always turned on globally regardless of whether there are handlers that need to be intercepted
* We are filtering client side instead of with BiDi UrlPattern
* We are intercepting all network traffic; we should default to just http/https/ws/wss unless the user specifies otherwise

Not Working:

* Multiple Handler Support
* Aborting requests
* Mocking requests

