from playwright.sync_api import sync_playwright
from pathlib import Path

with sync_playwright() as p:
    b=p.chromium.launch()
    for w in [390,1440]:
        t=b.new_page(viewport=dict(width=w,height=900),device_scale_factor=0.5)
        errors = []
        t.on("pageerror", lambda error: errors.append(str(error)))
        t.goto(Path(__file__).resolve().parents[1].joinpath("demo/index.html").as_uri())
        c=t.locator('#cloud')

        for key,val in [('End','217 fewer'),('ArrowLeft','step 780'),('Home','step 60')]:
            c.locator('input').press(key)
            assert val in c.inner_text(),c.inner_text()
        assert t.evaluate('document.documentElement.scrollWidth')<=w
        assert not errors, errors
        print(w,'OK')

