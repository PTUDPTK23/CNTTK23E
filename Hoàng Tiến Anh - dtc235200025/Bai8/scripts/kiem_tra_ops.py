"""Kiểm thử tích hợp OpsDemo trên máy; dừng hai tiến trình do script tạo khi xong."""
from pathlib import Path
import json
import subprocess
import time
import urllib.request
import urllib.error

ROOT = Path(__file__).resolve().parents[1]
processes = []
results = []

def request(port, path, method='GET', body=None, key=None):
    headers = {'Content-Type': 'application/json'}
    if key:
        headers['Idempotency-Key'] = key
    data = body.encode() if isinstance(body, str) else json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(f'http://localhost:{port}{path}', data=data, method=method, headers=headers)
    try:
        response = urllib.request.urlopen(req, timeout=25)
    except urllib.error.HTTPError as ex:
        response = ex
    with response:
        text = response.read().decode()
        try:
            value = json.loads(text)
        except ValueError:
            value = text
        return response.code, value

def check(name, ok, value):
    results.append({'case': name, 'passed': bool(ok), 'actual': value})
    print(f'{"PASS" if ok else "FAIL"} {name}', flush=True)
    if not ok:
        raise AssertionError(f'{name}: {value}')

def start(name, port):
    folder = ROOT / f'OpsDemo/src/{name}'
    log = open(ROOT / f'.tools/{name}-local.log', 'w', encoding='utf-8')
    p = subprocess.Popen(['dotnet', str(folder / f'bin/Debug/net10.0/{name}.dll'), '--urls', f'http://localhost:{port}'], cwd=folder, stdout=log, stderr=subprocess.STDOUT)
    processes.append((p, log))
    for _ in range(100):
        if p.poll() is not None:
            raise RuntimeError(f'{name} thoat som, xem .tools/{name}-local.log')
        try:
            if request(port, '/health')[0] == 200:
                return p
        except OSError:
            pass
        time.sleep(.2)
    raise TimeoutError(name)

def fault(mode, count, delay=3000):
    return request(5100, '/admin/fault', 'POST', {'mode': mode, 'count': count, 'delayMs': delay})

(ROOT / '.tools').mkdir(exist_ok=True)
try:
    backend = start('BackendWorker', 5100)
    start('WebApi', 5000)
    code, body = request(5000, '/api/status')
    check('status binh thuong', code == 200 and body['student'] == 'dtc235200025', body)
    check('readiness', request(5000, '/health/ready')[0] == 200, '200 Healthy')
    fault('fail', 2)
    code, body = request(5000, '/api/status')
    check('retry 2 lan 503 roi thanh cong', code == 200 and body['elapsedMs'] > 1000, body)
    fault('slow', 1)
    code, body = request(5000, '/api/status')
    check('timeout 2s roi retry', code == 200 and body['elapsedMs'] >= 2000, body)
    fault('fail', 10)
    code, body = request(5000, '/api/status')
    check('loi keo dai tra 503', code == 503, body)
    request(5100, '/admin/fault', 'DELETE')
    fault('lose-reply', 1)
    code, job = request(5000, '/api/jobs', 'POST', {'title': 'PT1a khong khoa'})
    tasks = request(5100, '/api/tasks')[1]
    matching = [t for t in tasks['tasks'] if t['jobId'] == job['jobId']]
    check('PT1a tao 2 task cung job', code == 201 and len(matching) == 2, {'job': job, 'tasks': matching})
    fault('lose-reply', 1)
    code, job = request(5000, '/api/jobs', 'POST', {'title': 'PT1b co khoa'}, 'dtc235200025-test-integration')
    tasks = request(5100, '/api/tasks')[1]
    matching = [t for t in tasks['tasks'] if t['jobId'] == job['jobId']]
    check('PT1b chi 1 task replay true', code == 200 and job['backend']['replay'] and len(matching) == 1, {'job': job, 'tasks': matching})
    code, body = request(5000, '/api/jobs', 'POST', '{"title":')
    check('JSON hong 400', code == 400, code)
    backend.terminate()
    backend.wait(timeout=10)
    live = request(5000, '/health')[0]
    ready = request(5000, '/health/ready')[0]
    check('loi mot phan live=200 ready=503', live == 200 and ready == 503, {'liveness': live, 'readiness': ready})
finally:
    for p, log in reversed(processes):
        if p.poll() is None:
            p.terminate()
            p.wait(timeout=10)
        log.close()
    (ROOT / '.tools/ket_qua_ops.json').write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding='utf-8')
