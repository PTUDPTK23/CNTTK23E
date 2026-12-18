"""Recheck PT3 with enough time to observe management statistics before ACK."""
import runpy
from pathlib import Path
import threading
import time
from playwright.sync_api import sync_playwright

lab=runpy.run_path(str(Path(__file__).with_name('resubmit-evidence.py')))
server=lab['ThreadingHTTPServer'](('127.0.0.1',5018),lab['Handler'])
threading.Thread(target=server.serve_forever,daemon=True).start()
emit=lab['emit'];command=lab['command'];start=lab['start'];stop=lab['stop']
metrics=lab['metrics'];show=lab['show'];request=lab['request'];logs=lab['LOG']
try:
    lab['broker_ready']()
    # The dedicated lab queue may contain a job returned by an interrupted run.
    command(['docker','exec','bai6-resubmit-rabbitmq','rabbitmqctl','purge_queue',lab['QUEUE']])
    with sync_playwright() as pw:
        browser=pw.chromium.launch(channel='msedge',headless=True)
        ctx=browser.new_context(viewport={'width':1920,'height':1120})
        login=ctx.new_page();login.goto(lab['MANAGEMENT'])
        login.locator('input[name=username]').fill('guest')
        login.locator('input[name=password]').fill('guest')
        login.locator('input[type=submit]').click();login.wait_for_timeout(1500)
        page=ctx.new_page();page.goto('http://localhost:5018')
        def capture(name):
            page.wait_for_timeout(18000)
            page.locator('iframe').evaluate('(f)=>f.src=f.src')
            page.wait_for_timeout(5000)
            page.screenshot(path=str(lab['IMAGES']/(name+'.png')))
            page.screenshot(path=str(lab['IMAGES']/(name+'-web.png')))
            (lab['OUT']/(name+'.txt')).write_text('\n'.join(logs),encoding='utf-8')
        emit('PT3a - W1 cham 120 giay, chua ACK; quan sat Unacked 1')
        api=start('Submission.Api','PT3-recheck-api')
        w=start('Grading.Worker','PT3-W1',delay=120)
        assert request(dict(assignmentId=1,studentId='dtc245200211',answerText='PT3 recheck before ACK'))[0]==202
        time.sleep(2);show('PT3-W1');metrics();capture('PT3a')
        logs.clear();emit('PT3b - Tat W1, Ready 1; W2 nhan GIAO LAI')
        stop(w);time.sleep(3);metrics()
        w=start('Grading.Worker','PT3-W2');time.sleep(4);show('PT3-W2');metrics();capture('PT3b')
        stop(w);stop(api);browser.close()
finally:
    for p,f,name in lab['PROCESSES']:
        if p.poll() is None:
            p.terminate();p.wait(timeout=10)
        f.close()
    server.shutdown()
