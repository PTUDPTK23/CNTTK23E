"""Run real lab cases. Capture the live test console and RabbitMQ UI in Chromium."""
import base64
import html
import json
import os
from pathlib import Path
import subprocess
import threading
import time
import urllib.request
import urllib.error
import ctypes
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'evidence' / 'resubmit'
OUT.mkdir(parents=True, exist_ok=True)
IMAGES = ROOT / 'anh'
SRC = ROOT / 'AsyncQueueSubmissionSystem' / 'src'
LOG = []
PROCESSES = []
API = 'http://localhost:5017'
MANAGEMENT = 'http://localhost:15679'
QUEUE = 'edusubmit.grading.jobs'
ENV = dict(os.environ, RabbitMq__Port='5679', RabbitMq__QueueName=QUEUE,
           Logging__LogLevel__Default='Warning')
SHA = subprocess.check_output(['git', '-C', str(ROOT), 'rev-parse', '--short', 'HEAD'], text=True).strip()

def emit(s):
    LOG.append(str(s))
    print(s, flush=True)

def command(args):
    emit('PS> ' + ' '.join(args))
    r = subprocess.run(args, text=True, capture_output=True, encoding='utf-8', errors='replace')
    emit(r.stdout + r.stderr)
    if r.returncode:
        raise RuntimeError('Command failed')
    return r.stdout

def start(project, name, legacy=False, delay=2):
    dll = SRC / project / 'bin/Resubmit/Debug/net10.0' / (project + '.dll')
    args = ['dotnet', str(dll)]
    if project == 'Submission.Api':
        args += ['--urls', API]
    emit(f'PS> WORKER_NAME={name}; GRADING_DELAY_SECONDS={delay}; Lab__LegacyMissingAnswer={str(legacy).lower()}')
    emit('PS> dotnet ' + str(dll.relative_to(ROOT)) + (' --urls '+API if project=='Submission.Api' else ''))
    f = open(OUT / (name + '.log'), 'w', encoding='utf-8')
    p = subprocess.Popen(args, env=dict(ENV, WORKER_NAME=name,
        GRADING_DELAY_SECONDS=str(delay), Lab__LegacyMissingAnswer=str(legacy).lower()),
        stdout=f, stderr=subprocess.STDOUT)
    PROCESSES.append((p, f, name))
    time.sleep(2)
    if p.poll() is not None:
        raise RuntimeError((OUT / (name+'.log')).read_text(encoding='utf-8'))
    return p

def stop(p):
    emit(f'PS> Stop-Process -Id {p.pid} # worker/API thu nghiem')
    p.terminate()
    p.wait(timeout=10)

def show(name):
    lines=(OUT / (name + '.log')).read_text(encoding='utf-8').splitlines()
    if name == 'PT2-api':
        lines = [line for line in lines if 'BrokerUnreachableException' in line or 'None of the specified endpoints' in line]
    emit('\n'.join(line for line in lines if 'Microsoft.' not in line)[-3500:])

def request(body=None, path='/api/submissions', raw=None):
    data = raw if raw is not None else (None if body is None else json.dumps(body).encode())
    emit('PS> ' + ('GET ' if data is None else 'POST ') + API + path)
    if data is not None:
        emit(data.decode())
    req = urllib.request.Request(API+path, data=data, headers={'Content-Type':'application/json'})
    try:
        with urllib.request.urlopen(req, timeout=20) as r:
            status, value = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, value = e.code, e.read().decode()
    emit('HTTP ' + str(status))
    if status == 500:
        emit('BrokerUnreachableException' if 'BrokerUnreachableException' in value else value[:300])
    else:
        emit(value)
    return status, value

def metrics():
    return command(['docker','exec','bai6-resubmit-rabbitmq','rabbitmqctl','list_queues',
                    'name','messages_ready','messages_unacknowledged','consumers'])

def broker_ready():
    for i in range(45):
        try:
            req=urllib.request.Request(MANAGEMENT+'/api/overview', headers={
                'Authorization':'Basic '+base64.b64encode(b'guest:guest').decode()})
            urllib.request.urlopen(req, timeout=2).close()
            return
        except Exception:
            time.sleep(1)
    raise RuntimeError('Broker not ready')

class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path == '/state':
            payload=json.dumps({'log':'\n'.join(LOG)}, ensure_ascii=False).encode()
        else:
            payload=('''<!doctype html><meta charset="utf-8"><title>Bai6 - Live test console</title>
<style>body{margin:0;background:#101820;color:#edf4fc;font:18px Consolas,monospace}
header{padding:14px;background:#24364a;font-size:18px}main{display:flex;height:940px}
pre{width:55%;margin:0;padding:14px;overflow:auto;white-space:pre-wrap;word-break:break-word;font-size:18px;line-height:1.35}
iframe{width:45%;background:white;border:0}</style>
<header>LIVE TEST CONSOLE — Trịnh Ngọc Tường — DTC245200211<br>'''+html.escape(str(ROOT))+'''
<br>PS&gt; git rev-parse --short HEAD → '''+html.escape(SHA)+'''
<br>Broker riêng 5679 / 15679 (5672 / 15672 đang dùng bởi ứng dụng khác)</header>
<main><pre id="log"></pre><iframe src="'''+MANAGEMENT+'''/#/queues"></iframe></main>
<script>setInterval(async()=>{let s=await(await fetch('/state')).json();let el=document.querySelector('#log');el.textContent=s.log;el.scrollTop=el.scrollHeight},400)</script>''').encode()
        self.send_response(200);self.send_header('Content-Type','application/json' if self.path=='/state' else 'text/html; charset=utf-8')
        self.end_headers();self.wfile.write(payload)
    def log_message(self,*args):
        pass

def main():
    from playwright.sync_api import sync_playwright
    server=ThreadingHTTPServer(('127.0.0.1',5018),Handler)
    threading.Thread(target=server.serve_forever,daemon=True).start()
    with sync_playwright() as pw:
        browser=pw.chromium.launch(channel='msedge',headless=True)
        context=browser.new_context(viewport={'width':1920,'height':1120},http_credentials={'username':'guest','password':'guest'})
        login=context.new_page()
        broker_ready()
        login.goto(MANAGEMENT)
        login.locator('input[name=username]').fill('guest')
        login.locator('input[name=password]').fill('guest')
        login.locator('input[type=submit]').click()
        login.wait_for_timeout(1500)
        page=context.new_page();page.goto('http://localhost:5018')
        def capture(name):
            # Management statistics can lag the exact rabbitmqctl values by a few seconds.
            time.sleep(10)
            page.locator('iframe').evaluate('(f)=>f.src="'+MANAGEMENT+'/#/queues"')
            page.wait_for_timeout(3500)
            page.screenshot(path=str(IMAGES/(name+'.png')))
            (OUT/(name+'.txt')).write_text('\n'.join(LOG),encoding='utf-8')
            if os.environ.get('BAI6_NATIVE_CAPTURE') == 'true':
                # Capture the actual console window, without rendering text into an image.
                from PIL import ImageGrab
                from ctypes import wintypes
                (IMAGES/(name+'.png')).replace(IMAGES/(name+'-web.png'))
                ctypes.windll.kernel32.SetConsoleTitleW('Bai6 Evidence - dtc245200211')
                os.system('cls')
                print('\n'.join(LOG), flush=True)
                print('\nTHU MUC: '+str(ROOT), flush=True)
                print('PS> git rev-parse --short HEAD\n'+SHA, flush=True)
                handles=[]
                @ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)
                def visit(hwnd, _):
                    buf=ctypes.create_unicode_buffer(512)
                    ctypes.windll.user32.GetWindowTextW(hwnd,buf,512)
                    if 'Bai6 Evidence' in buf.value and ctypes.windll.user32.IsWindowVisible(hwnd):
                        handles.append(hwnd)
                    return True
                ctypes.windll.user32.EnumWindows(visit,0)
                if not handles:
                    raise RuntimeError('Native console window not found')
                hwnd=handles[-1]
                ctypes.windll.user32.ShowWindow(hwnd,3)
                ctypes.windll.user32.SetForegroundWindow(hwnd)
                time.sleep(2)
                r=wintypes.RECT()
                ctypes.windll.user32.GetWindowRect(hwnd,ctypes.byref(r))
                ImageGrab.grab(bbox=(max(0,r.left),max(0,r.top),r.right,r.bottom)).save(IMAGES/(name+'.png'))
            assert (IMAGES/(name+'.png')).stat().st_size <= 1_000_000
        def reset(title):
            LOG.clear();emit(title);emit('RabbitMq__Port=5679; RabbitMq__QueueName='+QUEUE)
        reset('CD1 - API + Worker cham bai thanh cong')
        api=start('Submission.Api','CD-api');w=start('Grading.Worker','CD-worker')
        status,value=request(dict(assignmentId=1,studentId='dtc245200211',answerText='Bai lam RabbitMQ cua Trinh Ngoc Tuong.',priority=3))
        assert status==202
        time.sleep(3);show('CD-worker');metrics();capture('CD1');stop(w)
        reset('CD2 - API van tiep nhan khi Worker tat')
        assert request(dict(assignmentId=1,studentId='dtc245200211',answerText='Bai nop khi worker dang tat'))[0]==202
        metrics();capture('CD2')
        w=start('Grading.Worker','CD-drain');time.sleep(4);stop(w);stop(api)
        reset('PT1 - Tai hien ban giao trinh chua kiem tra AnswerText (LAB ONLY)')
        api=start('Submission.Api','PT1-api',legacy=True);w=start('Grading.Worker','PT1-worker',legacy=True)
        assert request(dict(assignmentId=1,studentId='dtc245200211'))[0]==202
        time.sleep(2);show('PT1-worker');metrics();capture('PT1');stop(w);stop(api)
        command(['docker','exec','bai6-resubmit-rabbitmq','rabbitmqctl','purge_queue',QUEUE])
        reset('PT2 - Tat broker thu nghiem roi POST')
        api=start('Submission.Api','PT2-api')
        command(['docker','stop','bai6-resubmit-rabbitmq'])
        assert request(dict(assignmentId=1,studentId='dtc245200211',answerText='Bai nop khi broker tat'))[0]==500
        show('PT2-api');capture('PT2')
        command(['docker','start','bai6-resubmit-rabbitmq']);broker_ready()
        reset('PT3a - W1 dang cham, chua ACK')
        w=start('Grading.Worker','PT3-W1',delay=45)
        assert request(dict(assignmentId=1,studentId='dtc245200211',answerText='PT3 kiem tra giao lai'))[0]==202
        show('PT3-W1');metrics();capture('PT3a')
        reset('PT3b - Tat W1, Ready 1; bat W2 nhan GIAO LAI')
        stop(w);time.sleep(3);metrics()
        w=start('Grading.Worker','PT3-W2');time.sleep(3);show('PT3-W2');metrics();capture('PT3b');stop(w)
        reset('PT4a - Worker tat, nop 3 bai, Ready 3')
        for i in range(3):
            assert request(dict(assignmentId=1,studentId='dtc245200211',answerText='PT4 bai '+str(i)))[0]==202
        metrics();capture('PT4a')
        reset('PT4b - Bat Worker, xu ly du 3 bai, queue ve 0')
        w=start('Grading.Worker','PT4-worker');time.sleep(8);show('PT4-worker');metrics();capture('PT4b');stop(w)
        reset('API validation (default safe mode)')
        assert request(path='/')[0]==200
        assert request(path='/api/submissions/999999')[0]==404
        assert request(dict(assignmentId=1,studentId='dtc245200211'))[0]==400
        assert request(dict(assignmentId=1,studentId='dtc245200211',answerText='ok',priority=9))[0]==400
        assert request(raw=b'{ abc')[0]==400
        (OUT/'validation.txt').write_text('\n'.join(LOG),encoding='utf-8')
        stop(api);browser.close();server.shutdown()

if __name__=='__main__':
    try:
        main()
    finally:
        for p,f,name in PROCESSES:
            if p.poll() is None:
                p.terminate();p.wait(timeout=10)
            f.close()
