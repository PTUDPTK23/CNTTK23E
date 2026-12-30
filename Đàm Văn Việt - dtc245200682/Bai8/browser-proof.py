"""Open the real local RabbitMQ management UI for desktop proof screenshots."""
from pathlib import Path
import sys,time
from playwright.sync_api import sync_playwright

root=Path(__file__).parent
route=sys.argv[1] if len(sys.argv)>1 else 'connections'
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=False,args=['--window-position=0,0','--window-size=1536,540'])
    context=browser.new_context(no_viewport=True)
    page=context.new_page()
    page.goto('http://localhost:15688/')
    page.locator('input[name="username"]').fill('guest')
    page.locator('input[name="password"]').fill('guest')
    page.locator('input[type="submit"]').click()
    page.wait_for_selector('#logout')
    page.goto('http://localhost:15688/#/'+route)
    page.wait_for_timeout(2000)
    (root/'evidence/browser-ready').write_text(route)
    until=time.monotonic()+180
    while time.monotonic()<until and not (root/'evidence/browser-stop').exists():
        page.wait_for_timeout(500)
    browser.close()
