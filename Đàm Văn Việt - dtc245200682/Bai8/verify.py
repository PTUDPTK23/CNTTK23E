"""Integration checks against real .NET processes, containers and RabbitMQ.
Run each phase in order; fault phases deliberately stop only this Compose project.
"""
import base64
import json
import os
from pathlib import Path
import subprocess
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime

ROOT = Path(__file__).resolve().parent
EVIDENCE = ROOT / 'evidence'
EVIDENCE.mkdir(exist_ok=True)
MSSV = 'dtc245200682'
PHASE = sys.argv[1] if len(sys.argv) > 1 else 'ops'
results = []

class Tee:
    def __init__(self, stream, file): self.stream, self.file = stream, file
    def write(self, s): self.stream.write(s); self.file.write(s); self.file.flush()
    def flush(self): self.stream.flush(); self.file.flush()
sys.stdout.reconfigure(encoding='utf-8')
sys.stdout = Tee(sys.stdout, (EVIDENCE / f'{PHASE}.log').open('w', encoding='utf-8'))

def command(args, base='EduSubmitCompose', check=True):
    print(f'PS {ROOT / base}> ' + ' '.join(args), flush=True)
    r = subprocess.run(args, cwd=ROOT/base, capture_output=True, encoding='utf-8', errors='replace', timeout=180)
    print(r.stdout.strip())
    if r.stderr: print(r.stderr.strip())
    if check: assert r.returncode == 0, (args, r.returncode)
    return r

def docker(*args, base='EduSubmitCompose', check=True):
    return command(['docker', 'compose', *args], base, check)

def http(method, url, body=None, expected=None, headers=None):
    data = json.dumps(body).encode() if body is not None and not isinstance(body, bytes) else body
    h = {'Content-Type':'application/json', **(headers or {})}
    req = urllib.request.Request(url, data=data, method=method, headers=h)
    start = time.monotonic()
    try: response = urllib.request.urlopen(req, timeout=35)
    except urllib.error.HTTPError as e: response = e
    raw = response.read().decode()
    try: value = json.loads(raw)
    except json.JSONDecodeError: value = raw
    item = dict(method=method, url=url, status=response.code, elapsedMs=round((time.monotonic()-start)*1000), body=value)
    results.append(item)
    print(f'{method} {url} -> HTTP {response.code} ({item["elapsedMs"]} ms)')
    display = value
    if '/api/queues/' in url and isinstance(value, dict):
        display = {k:value.get(k) for k in ['name','node','durable','messages_ready','messages_unacknowledged','consumers']}
    if '/bindings/source' in url and isinstance(value, list):
        display = [{k:x.get(k) for k in ['source','destination','routing_key']} for x in value]
    print(json.dumps(display, ensure_ascii=False), flush=True)
    if expected is not None: assert response.code == expected, item
    return value

def wait(url, timeout=60):
    until = time.monotonic()+timeout
    while time.monotonic()<until:
        try:
            with urllib.request.urlopen(url, timeout=3) as r:
                if r.status==200: return
        except Exception: pass
        time.sleep(1)
    raise RuntimeError(f'Timeout waiting for {url}')

def fault(mode, count=1, delay=3000):
    return http('POST','http://localhost:5100/admin/fault',dict(mode=mode,count=count,delayMs=delay),200)

def submit():
    return http('POST','http://localhost:5200/api/submissions',dict(assignmentId=1,studentId=MSSV,answerText='Docker Compose khoi dong ca he thong bang mot lenh.'),202)['submissionId']

def notification(id):
    wait(f'http://localhost:5300/api/submissions/{id}/notifications', 40)
    v=http('GET',f'http://localhost:5300/api/submissions/{id}/notifications',expected=200)
    assert v['status']=='Graded' and v['studentId']==MSSV
    return v

def management(path):
    return http('GET','http://localhost:15688/api/'+path,expected=200,
                headers={'Authorization':'Basic '+base64.b64encode(b'guest:guest').decode()})

def state(name,value=None):
    p=EVIDENCE/(name+'.json')
    if value is not None: p.write_text(json.dumps(value,indent=2,ensure_ascii=False),encoding='utf-8')
    else: return json.loads(p.read_text(encoding='utf-8'))

print(f'[{MSSV}] {datetime.now().astimezone().isoformat()} PHASE {PHASE}',flush=True)
try:
    if PHASE=='ops':
        docker('ps',base='OpsDemo')
        for path in ['/health','/health/ready','/api/config','/api/status']:
            http('GET','http://localhost:5000'+path,expected=200)
        fault('fail',2)
        v=http('GET','http://localhost:5000/api/status',expected=200)
        assert v['elapsedMs']>1000
        state('B3-response',v)
        fault('slow',1)
        http('GET','http://localhost:5000/api/status',expected=200)
        fault('fail',10)
        http('GET','http://localhost:5000/api/status',expected=503)
        http('DELETE','http://localhost:5100/admin/fault',expected=204)
        http('POST','http://localhost:5000/api/jobs',{'title':''},400)
        http('POST','http://localhost:5000/api/jobs',b'{"title":',400)
        http('POST','http://localhost:5100/admin/fault',{'mode':'invalid','count':1},400)
        docker('logs','--tail','80','webapi',base='OpsDemo')
    elif PHASE in ['pt1a','pt1b']:
        fault('lose-reply')
        before=http('GET','http://localhost:5100/api/tasks',expected=200)['count']
        keyed=PHASE=='pt1b'
        v=http('POST','http://localhost:5000/api/jobs',{'title':PHASE+' '+MSSV},200 if keyed else 201,
               {'Idempotency-Key':MSSV+'-'+str(time.time_ns())} if keyed else {})
        tasks=http('GET','http://localhost:5100/api/tasks',expected=200)
        assert tasks['count']-before==(1 if keyed else 2)
        assert v['backend']['replay']==keyed
        state(PHASE+'-result',dict(response=v,tasks=tasks))
    elif PHASE=='ops-health':
        docker('stop','backendworker',base='OpsDemo')
        http('GET','http://localhost:5000/health',expected=200)
        http('GET','http://localhost:5000/health/ready',expected=503)
        http('GET','http://localhost:5000/api/status',expected=503)
        docker('logs','--tail','15','backendworker',base='OpsDemo')
        docker('start','backendworker',base='OpsDemo')
        wait('http://localhost:5100/health')
        http('GET','http://localhost:5000/health/ready',expected=200)
    elif PHASE=='edu':
        docker('up','-d','--wait')
        docker('ps')
        for url in ['http://localhost:5200/health','http://localhost:5300/health','http://localhost:5300/']:
            http('GET',url,expected=200)
        r=docker('run','--rm','realtime-client')
        assert 'SignalR: submission' in r.stdout and 'da cham xong' in r.stdout
        connections=management('connections')
        assert any(MSSV in x.get('client_properties',{}).get('connection_name','') for x in connections)
        id=submit(); notification(id)
        state('edu-id',id)
        v=http('GET',f'http://localhost:5200/api/submissions/{id}',expected=200)
        assert v['status']=='Processing'
        http('GET','http://localhost:5200/api/submissions/99999',expected=404)
        http('POST','http://localhost:5200/api/submissions',b'{"studentId":',400)
        http('POST','http://localhost:5200/api/submissions',dict(assignmentId=1,studentId=MSSV,answerText=''),400)
        http('GET','http://localhost:5300/api/submissions/99999/notifications',expected=404)
    elif PHASE=='pt2a':
        docker('stop','grading-worker')
        r=docker('run','--rm','--no-deps','realtime-client')
        assert 'Qua thoi gian' in r.stdout
        ids=[submit(),submit()]
        time.sleep(6)
        q=management('queues/%2F/edusubmit.grading.jobs')
        assert q['messages_ready']==3 and q['consumers']==0
        state('pt2-ids',ids)
        print(f'[{MSSV}] PT2a VERIFIED: Ready=3, Consumers=0; client timed out.')
    elif PHASE=='pt2b':
        docker('start','grading-worker')
        ids=state('pt2-ids')
        for id in ids: notification(id)
        r=docker('logs','--tail','12','grading-worker')
        assert r.stdout.index(str(ids[0]))<r.stdout.index(str(ids[1]))
        time.sleep(5)
        q=management('queues/%2F/edusubmit.grading.jobs')
        assert q['messages_ready']==0
    elif PHASE=='pt3a':
        docker('stop','rabbitmq')
        http('POST','http://localhost:5200/api/submissions',dict(assignmentId=1,studentId=MSSV,answerText='Nop luc RabbitMQ tat'),503)
        http('GET','http://localhost:5200/health',expected=200)
        docker('ps')
    elif PHASE=='pt3b':
        docker('start','rabbitmq')
        wait('http://localhost:15688',60)
        time.sleep(12)
        r=docker('run','--rm','realtime-client')
        assert 'SignalR: submission' in r.stdout and 'da cham xong' in r.stdout
        docker('ps')
    elif PHASE=='pt4':
        p=ROOT/'EduSubmitCompose/compose.yaml'
        original=p.read_text(encoding='utf-8')
        try:
            s=original.index('  grading-worker:')
            e=original.index('  realtime-client:')
            bad=original[:s]+original[s:e].replace('RabbitMq__HostName: rabbitmq','RabbitMq__HostName: localhost')+original[e:]
            p.write_text(bad,encoding='utf-8')
            print(bad[s:e])
            docker('up','-d','grading-worker')
            time.sleep(5)
            docker('ps','-a','grading-worker')
            r=docker('logs','--tail','20','grading-worker')
            assert 'BrokerUnreachableException' in r.stdout+r.stderr or 'Connection refused' in r.stdout+r.stderr
            r=command(['docker','inspect','edusubmit-'+MSSV+'-grading-worker-1','--format','{{.State.Status}}'])
            assert r.stdout.strip()=='exited'
        finally:
            p.write_text(original,encoding='utf-8')
            docker('up','-d','grading-worker')
            print(f'[{MSSV}] Restored RabbitMq__HostName: rabbitmq')
    elif PHASE=='analytics':
        docker('--profile','analytics','up','-d','analytics-worker')
        time.sleep(3)
        id=submit(); notification(id)
        time.sleep(2)
        r=docker('logs','--tail','10','analytics-worker')
        assert str(id) in r.stdout and 'submission.graded' in r.stdout
        bindings=management('exchanges/%2F/edusubmit.submission.events/bindings/source')
        assert any('analytics' in x['destination'] for x in bindings)
    elif PHASE=='images':
        command(['docker','images','--filter','reference=*dtc245200682*'])
        docker('ps')
    elif PHASE=='shutdown':
        docker('stop','backendworker',base='OpsDemo')
        r=command(['docker','inspect','opsdemo-'+MSSV+'-backendworker-1','--format','{{.State.ExitCode}}'],base='OpsDemo')
        assert r.stdout.strip()=='0'
        r=docker('logs','backendworker',base='OpsDemo')
        before=r.stdout.count('Tam biet!')
        assert before>0
        docker('start','backendworker',base='OpsDemo')
        wait('http://localhost:5100/health')
        docker('kill','backendworker',base='OpsDemo')
        docker('ps','-a',base='OpsDemo')
        r=command(['docker','inspect','opsdemo-'+MSSV+'-backendworker-1','--format','{{.State.ExitCode}}'],base='OpsDemo')
        assert r.stdout.strip()=='137'
        r=docker('logs','backendworker',base='OpsDemo')
        assert r.stdout.count('Tam biet!')==before
        docker('start','backendworker',base='OpsDemo')
        wait('http://localhost:5100/health')
        r=docker('ps','-q',base='OpsDemo')
        command(['docker','stats','--no-stream',*r.stdout.split()],base='OpsDemo')
    else: raise ValueError(PHASE)
    print(f'[{MSSV}] PASS {PHASE}',flush=True)
finally:
    state(PHASE+'-http-results',results)
