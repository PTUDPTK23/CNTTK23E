"""Build both solutions and audit the handover without publishing anything."""
from pathlib import Path
import hashlib,json,subprocess,urllib.request,urllib.error,base64
from datetime import datetime

root=Path(__file__).resolve().parent
e=root/'evidence'
checks=[]
def run(name,args,cwd=root):
    p=subprocess.run(args,cwd=cwd,capture_output=True,encoding='utf-8',errors='replace',timeout=120)
    (e/name).write_text('PS '+str(cwd)+'> '+' '.join(args)+'\n'+p.stdout+'\n'+p.stderr,encoding='utf-8')
    assert p.returncode==0,(name,p.stdout,p.stderr)
    return p.stdout
def check(name,passed):
    checks.append(dict(check=name,passed=bool(passed)))
    assert passed,name
    print('PASS',name,flush=True)
for base in ['OpsDemo','EduSubmitCompose']:
    out=run('build-'+base+'.log',['dotnet','build','-c','Release'],root/base)
    check('Build '+base, '0 Error(s)' in out)
    cfg=run('compose-'+base+'.json',['docker','compose','config','--format','json'],root/base)
    check('Compose valid '+base,'dtc245200682' in json.loads(cfg)['name'])
    count=sum(1 for x in (root/base/'requests.http').read_text(encoding='utf-8').splitlines() if x.startswith('###'))
    check('HTTP cases '+base,count>=(12 if base=='OpsDemo' else 8))
    check('MSSV .env '+base,'MSSV=dtc245200682' in (root/base/'.env').read_text())
run('docker-images.log',['docker','images','--filter','reference=opsdemo-dtc245200682-*','--filter','reference=edusubmit-dtc245200682/*','--format','table {{.Repository}}:{{.Tag}}\t{{.ID}}\t{{.Size}}'])
for base in ['OpsDemo','EduSubmitCompose']:
    run('ps-'+base+'.log',['docker','compose','ps','--format','table {{.Name}}\t{{.Status}}\t{{.Ports}}'],root/base)
for path in ['OpsDemo/src/Shared/StudentInfo.cs','EduSubmitCompose/src/EduSubmit.Contracts/StudentInfo.cs']:
    check('MSSV '+path,'dtc245200682' in (root/path).read_text(encoding='utf-8'))
check('Required six Dockerfiles',all((root/p).exists() for p in [
    'OpsDemo/src/WebApi/Dockerfile','OpsDemo/src/BackendWorker/Dockerfile',
    *['EduSubmitCompose/docker/'+n+'.Dockerfile' for n in ['Submission.Api','Notification.Api','Grading.Worker','Submission.RealtimeClient']]]))
for name in ['B1','B2','B3','B4','B5','B6','B7','O1','O4','O5','O7','O11','E3','PT1a','PT1b','PT2a','PT2b','PT3a','PT3b','PT4']:
    p=root/'anh'/(name+'.png')
    check('Screenshot file exists and size valid: '+name,p.is_file() and p.stat().st_size<1024*1024)
# This validates bytes against a separate visual review, not image semantics automatically.
review=json.loads((e/'image-review.json').read_text(encoding='utf-8'))
check('All 20 images match the separate visual review',len(review['images'])==20 and all(
    hashlib.sha256((root/x['file']).read_bytes()).hexdigest()==x['sha256'] and x['contentVerified']
    for x in review['images']))
for phase in ['ops','pt1a','pt1b','ops-health','shutdown','edu','pt2a','pt2b','pt3a','pt3b','pt4','analytics']:
    check('Integration '+phase,('PASS '+phase) in (e/(phase+'.log')).read_text(encoding='utf-8'))
for url,expected in [
    ('http://localhost:5000/health',200),('http://localhost:5000/health/ready',200),
    ('http://localhost:5200/health',200),('http://localhost:5300/health',200),
    ('http://localhost:5200/api/submissions/68207',404)]:
    try:r=urllib.request.urlopen(url,timeout=10)
    except urllib.error.HTTPError as ex:r=ex
    check(f'Final HTTP {expected} '+url,r.code==expected)
req=urllib.request.Request('http://localhost:15688/api/queues/%2F/edusubmit.grading.jobs',headers={'Authorization':'Basic '+base64.b64encode(b'guest:guest').decode()})
q=json.load(urllib.request.urlopen(req,timeout=10))
(e/'final-queue.json').write_text(json.dumps(q,indent=2),encoding='utf-8')
check('Grading queue empty, consumer online',q['messages_ready']==0 and q['messages_unacknowledged']==0 and q['consumers']==1)
check('PT4 config restored','RabbitMq__HostName: localhost' not in (root/'EduSubmitCompose/compose.yaml').read_text())
req=urllib.request.Request('http://localhost:5100/api/tasks',data=b'{"jobId":0,"title":""}',method='POST',headers={'Content-Type':'application/json'})
try:r=urllib.request.urlopen(req,timeout=10)
except urllib.error.HTTPError as ex:r=ex
check('Backend rejects invalid JobId/title',r.code==400)
tracked=run('git-tracked.log',['git','-c','safe.directory=D:/ptudpt/bai8','ls-files'])
check('No generated build files tracked',all('/bin/' not in x and '/obj/' not in x for x in tracked.splitlines()))
commits=run('git-history.log',['git','-c','safe.directory=D:/ptudpt/bai8','log','--format=%h %s'])
check('At least 8 local commits',len(commits.strip().splitlines())>=8)
manifest=[dict(file=p.relative_to(root).as_posix(),bytes=p.stat().st_size,sha256=hashlib.sha256(p.read_bytes()).hexdigest()) for p in sorted((root/'anh').glob('*.png'))]
(e/'screenshot-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
(e/'final-audit.json').write_text(json.dumps(dict(time=datetime.now().astimezone().isoformat(),checks=checks),indent=2),encoding='utf-8')
check('Document links point to existing files',all((root/p).exists() for p in __import__('re').findall(r'\]\(([^)]+)\)',(root/'README.md').read_text(encoding='utf-8')) if not p.startswith('http')))
(e/'final-audit.json').write_text(json.dumps(dict(time=datetime.now().astimezone().isoformat(),checks=checks),indent=2),encoding='utf-8')
print(f'{len(checks)} checks passed; local only, no push/PR.')
