"""Chạy: python scripts/kiem_tra_compose.py ops|edu. Cần build image trước.
Kiểm thử có dừng broker/worker, chỉ dùng cho hệ thống bài thực hành.
"""
from pathlib import Path
import base64
import json
import subprocess
import sys
import time
import urllib.request
import urllib.error

ROOT = Path(__file__).resolve().parents[1]
MODE = sys.argv[1]
FOLDER = ROOT / ('OpsDemo' if MODE == 'ops' else 'EduSubmitCompose')
results = []

def compose(*args, extra=None, check=True):
    files = ['-f', 'compose.yaml'] + (['-f', str(extra)] if extra else [])
    r = subprocess.run(['docker', 'compose', *files, *args], cwd=FOLDER, capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=180)
    if check and r.returncode:
        raise RuntimeError(r.stdout + r.stderr)
    return r.stdout + r.stderr

def req(port, path, method='GET', body=None, key=None):
    data = json.dumps(body).encode() if body is not None else None
    headers = {'Content-Type': 'application/json'}
    if key:
        headers['Idempotency-Key'] = key
    if port == 15672:
        headers['Authorization'] = 'Basic ' + base64.b64encode(b'guest:guest').decode()
    r = urllib.request.Request(f'http://localhost:{port}{path}', data=data, method=method, headers=headers)
    try:
        response = urllib.request.urlopen(r, timeout=45)
    except urllib.error.HTTPError as ex:
        response = ex
    with response:
        text = response.read().decode()
        try:
            body = json.loads(text)
        except ValueError:
            body = text
        return response.code, body

def check(name, passed, actual):
    results.append({'case': name, 'passed': bool(passed), 'actual': actual})
    print(f'{"PASS" if passed else "FAIL"} {name}', flush=True)
    if not passed:
        raise AssertionError(actual)

def submit():
    code, body = req(5200, '/api/submissions', 'POST', {'assignmentId': 1, 'studentId': 'dtc235200025', 'answerText': 'Docker Compose khoi dong ca he thong bang mot lenh.'})
    if code != 202:
        raise AssertionError((code, body))
    return body['submissionId']

def grade(id):
    for _ in range(80):
        code, body = req(5300, f'/api/submissions/{id}/notifications')
        if code == 200:
            return body
        time.sleep(.25)
    raise TimeoutError(id)

(ROOT / '.tools').mkdir(exist_ok=True)
try:
    compose('up', '-d', '--wait')
    if MODE == 'ops':
        code, body = req(5000, '/api/config')
        check('B2 cau hinh Docker', code == 200 and body['runMode'] == 'docker-compose' and body['backendUrl'] == 'http://backendworker:8080', body)
        code, body = req(5000, '/api/status')
        check('hai container ten may khac nhau', code == 200 and body['webapi'] != body['backend']['backend'], body)
        req(5100, '/admin/fault', 'POST', {'mode': 'fail', 'count': 2})
        code, body = req(5000, '/api/status')
        check('B3 retry Docker', code == 200 and body['elapsedMs'] > 1000, body)
        for with_key in [False, True]:
            req(5100, '/admin/fault', 'POST', {'mode': 'lose-reply', 'count': 1})
            code, job = req(5000, '/api/jobs', 'POST', {'title': 'Kiem thu container'}, 'dtc235200025-compose-test' if with_key else None)
            tasks = req(5100, '/api/tasks')[1]['tasks']
            matching = [t for t in tasks if t['jobId'] == job['jobId']]
            check('PT1b' if with_key else 'PT1a', code == (200 if with_key else 201) and len(matching) == (1 if with_key else 2), {'job': job, 'tasks': matching})
        compose('stop', 'backendworker')
        logs = compose('logs', '--tail', '30', 'backendworker')
        check('O11 dung em', 'Tam biet!' in logs, logs)
        compose('start', 'backendworker')
        compose('kill', 'backendworker')
        ps = compose('ps', '-a', '--format', 'json')
        check('O11 SIGKILL exit 137', '137' in ps, ps)
    else:
        ps = compose('ps', '--format', 'json')
        rows = [json.loads(line) for line in ps.splitlines() if line.startswith('{')]
        check('B4 bon container ba healthy', len(rows) == 4 and sum(r.get('Health') == 'healthy' for r in rows) == 3, rows)
        client = compose('run', '--rm', 'realtime-client')
        check('B5 client SignalR trong container', 'da cham xong' in client and 'http://notification-api:8080/hubs/submissions' in client, client)
        id = submit()
        body = grade(id)
        check('B6 HTTP Graded', body['status'] == 'Graded' and body['studentId'] == 'dtc235200025', body)
        compose('stop', 'grading-worker')
        ids = [submit() for _ in range(3)]
        for _ in range(30):
            queue = req(15672, '/api/queues/%2F/edusubmit.grading.jobs')[1]
            if queue.get('messages_ready') == 3 and queue.get('consumers') == 0:
                break
            time.sleep(.5)
        check('PT2a Ready=3 Consumers=0', queue.get('messages_ready') == 3 and queue.get('consumers') == 0, {k: queue.get(k) for k in ['name', 'messages_ready', 'consumers']})
        compose('start', 'grading-worker')
        grades = [grade(id) for id in ids]
        check('PT2b cham het ba job cho', all(g['status'] == 'Graded' for g in grades), grades)
        compose('stop', 'rabbitmq')
        status, body = req(5200, '/api/submissions', 'POST', {'assignmentId': 1, 'studentId': 'dtc235200025', 'answerText': 'Nop luc RabbitMQ tat'})
        live = req(5200, '/health')[0]
        check('PT3a publish loi nhung liveness 200', status >= 500 and live == 200, {'postStatus': status, 'liveness': live, 'body': body})
        compose('start', 'rabbitmq')
        compose('up', '-d', '--wait', 'rabbitmq')
        time.sleep(10)
        client = compose('run', '--rm', 'realtime-client')
        check('PT3b ket noi tu phuc hoi', 'da cham xong' in client, client)
        override = ROOT / '.tools/compose.localhost.yaml'
        override.write_text('services:\n  grading-worker:\n    environment:\n      RabbitMq__HostName: localhost\n', encoding='utf-8')
        compose('up', '-d', 'grading-worker', extra=override)
        time.sleep(5)
        logs = compose('logs', '--tail', '40', 'grading-worker')
        ps = compose('ps', '-a', '--format', 'json', 'grading-worker')
        row = json.loads(next(l for l in ps.splitlines() if l.startswith('{')))
        check('PT4 localhost lam worker thoat', row['State'] == 'exited' and row['ExitCode'] != 0, {'container': row, 'logs': logs})
        compose('up', '-d', '--wait')
        analytics = FOLDER / 'compose.analytics.yaml'
        compose('up', '-d', '--wait', extra=analytics)
        client = compose('run', '--rm', 'realtime-client')
        bindings = req(15672, '/api/exchanges/%2F/edusubmit.submission.events/bindings/source')[1]
        check('BT4 Analytics co binding', any(b['destination'] == 'edusubmit.analytics.submission-events' for b in bindings), bindings)
        logs = compose('logs', '--tail', '20', 'analytics-worker', extra=analytics)
        check('BT4 Analytics nhan su kien', 'dtc235200025' in logs, logs)
finally:
    # Khôi phục cấu hình worker ngay cả khi một phép kiểm tra thất bại.
    if MODE == 'edu':
        compose('up', '-d', 'grading-worker', check=False)
    (ROOT / f'.tools/ket_qua_compose_{MODE}.json').write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding='utf-8')
