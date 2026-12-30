"""Integration test: RabbitMQ Compose + các tiến trình EduSubmit cục bộ.
Chạy sau docker compose up -d --wait rabbitmq trong EduSubmitCompose.
"""
from pathlib import Path
import json
import subprocess
import time
import urllib.request
import urllib.error

ROOT = Path(__file__).resolve().parents[1]
processes = []
results = []

def request(port, path, method='GET', body=None):
    data = body.encode() if isinstance(body, str) else json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(f'http://localhost:{port}{path}', data=data, method=method, headers={'Content-Type': 'application/json'})
    try:
        response = urllib.request.urlopen(req, timeout=40)
    except urllib.error.HTTPError as ex:
        response = ex
    with response:
        text = response.read().decode()
        try:
            body = json.loads(text)
        except ValueError:
            body = text
        return response.code, body

def check(name, ok, actual):
    results.append({'case': name, 'passed': bool(ok), 'actual': actual})
    print(f'{"PASS" if ok else "FAIL"} {name}', flush=True)
    if not ok:
        raise AssertionError(actual)

def start(name, port=None):
    folder = ROOT / f'EduSubmitCompose/src/{name}'
    log = open(ROOT / f'.tools/{name}-local.log', 'w', encoding='utf-8')
    cmd = ['dotnet', str(folder / f'bin/Debug/net10.0/{name}.dll')]
    if port:
        cmd.extend(['--urls', f'http://localhost:{port}'])
    p = subprocess.Popen(cmd, cwd=folder, stdout=log, stderr=subprocess.STDOUT)
    processes.append((p, log))
    if port:
        for _ in range(100):
            if p.poll() is not None:
                raise RuntimeError(f'{name} exited')
            try:
                if request(port, '/health')[0] == 200:
                    return p
            except OSError:
                pass
            time.sleep(.2)
        raise TimeoutError(name)
    return p

def submit():
    return request(5200, '/api/submissions', 'POST', {'assignmentId': 1, 'studentId': 'dtc235200025', 'answerText': 'Docker Compose khoi dong ca he thong phan tan bang mot lenh.'})

def wait_grade(id):
    for _ in range(60):
        code, body = request(5300, f'/api/submissions/{id}/notifications')
        if code == 200:
            return body
        time.sleep(.25)
    raise TimeoutError(id)

(ROOT / '.tools').mkdir(exist_ok=True)
try:
    start('Submission.Api', 5200)
    start('Notification.Api', 5300)
    worker = start('Grading.Worker')
    time.sleep(2)
    client = ROOT / 'EduSubmitCompose/src/Submission.RealtimeClient/bin/Debug/net10.0/Submission.RealtimeClient.dll'
    run = subprocess.run(['dotnet', str(client)], capture_output=True, text=True, encoding='utf-8', timeout=30)
    check('client nhan diem qua SignalR', run.returncode == 0 and 'da cham xong' in run.stdout, run.stdout)
    code, body = submit()
    check('nop bai 202 Processing', code == 202 and body['status'] == 'Processing', body)
    id = body['submissionId']
    grade = wait_grade(id)
    check('notification 200 Graded', grade['status'] == 'Graded' and grade['studentId'] == 'dtc235200025', grade)
    code, body = request(5200, f'/api/submissions/{id}')
    check('Submission.Api van Processing', code == 200 and body['status'] == 'Processing', body)
    check('bai khong ton tai 404', request(5200, '/api/submissions/99999')[0] == 404, 404)
    check('JSON hong 400', request(5200, '/api/submissions', 'POST', '{"assignmentId":1,"studentId":')[0] == 400, 400)
    worker.terminate()
    worker.wait(timeout=10)
    queued = []
    for _ in range(3):
        code, body = submit()
        check('PT2 nhan bai khi worker tat', code == 202, body)
        queued.append(body['submissionId'])
    time.sleep(3)
    check('PT2 chua co diem khi worker tat', all(request(5300, f'/api/submissions/{id}/notifications')[0] == 404 for id in queued), queued)
    start('Grading.Worker')
    grades = [wait_grade(id) for id in queued]
    check('PT2 bat lai worker cham het job cho', all(g['status'] == 'Graded' for g in grades), grades)
finally:
    for p, log in reversed(processes):
        if p.poll() is None:
            p.terminate()
            p.wait(timeout=10)
        log.close()
    (ROOT / '.tools/ket_qua_edusubmit.json').write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding='utf-8')
