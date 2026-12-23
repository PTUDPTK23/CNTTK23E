"""Integration checks against the existing local RabbitMQ; never stops user processes."""
from pathlib import Path
import subprocess, urllib.request, urllib.error, json, time, os, base64

ROOT=Path(__file__).resolve().parent
RUNTIME=ROOT/'evidence/runtime'
RUNTIME.mkdir(parents=True,exist_ok=True)
processes=[]
results=[]

def check(label, condition, detail=''):
    results.append({'case':label,'passed':bool(condition),'detail':detail})
    print(('PASS ' if condition else 'FAIL ')+label+' '+str(detail),flush=True)
    if not condition: raise AssertionError(label)

def request(url,method='GET',data=None):
    headers={}
    if data is not None:
        headers['Content-Type']='application/json'
        data=data.encode() if isinstance(data,str) else json.dumps(data).encode()
    if ':15672/' in url:
        headers['Authorization']='Basic '+base64.b64encode(b'guest:guest').decode()
    req=urllib.request.Request(url,data=data,headers=headers,method=method)
    try:
        with urllib.request.urlopen(req,timeout=10) as r: return r.status,r.read().decode()
    except urllib.error.HTTPError as e: return e.code,e.read().decode()

def start(name,project,args=(),env=None):
    log=RUNTIME/(name+'.log')
    handle=log.open('w',encoding='utf-8')
    p=subprocess.Popen(['dotnet',str(project),*args],cwd=ROOT,env={**os.environ,**(env or {})},
        stdout=handle,stderr=subprocess.STDOUT)
    processes.append((p,handle))
    return p,log

def stop(p):
    p.terminate()
    try:p.wait(timeout=5)
    except subprocess.TimeoutExpired:p.kill();p.wait()

def wait_http(url):
    for _ in range(60):
        try:
            if request(url)[0]==200:return
        except (OSError,TimeoutError):pass
        time.sleep(.25)
    raise RuntimeError('Service not ready: '+url)

def text(log):return log.read_text(encoding='utf-8',errors='replace')
def wait_text(log,value,timeout=12):
    end=time.time()+timeout
    while time.time()<end:
        if value in text(log):return True
        time.sleep(.2)
    return False

def post():
    status,body=request('http://localhost:5200/api/submissions','POST',
        {'assignmentId':1,'studentId':'dtc245200682','answerText':'Pub/sub giup worker phat su kien ma khong can biet dich vu nao se nhan.'})
    check('HTTP 3 POST accepted',status==202,body)
    return json.loads(body)['submissionId']

def wait_notification(id):
    for _ in range(50):
        status,body=request(f'http://localhost:5300/api/submissions/{id}/notifications')
        if status==200:return json.loads(body)
        time.sleep(.2)
    raise AssertionError('Notification timeout')

BASE=ROOT/'EventDrivenNotificationSystem/src'
def dll(name):return BASE/name/'bin/Debug/net10.0'/f'{name}.dll'
PUB=ROOT/'PubSubDemo/src/EventPublisher/bin/Debug/net10.0/EventPublisher.dll'
SUB=RUNTIME/'pubsub/EventSubscriber.dll'

try:
    # Own exclusive queues through a suffix, leaving the student's subscribers untouched.
    subs=[]
    for name,pattern in [('order','order.*'),('user','user.*'),('hash','#'),('orderhash','order.#')]:
        p,log=start('pub-'+name,SUB,[pattern],{'Demo__QueueSuffix':'.verify'})
        check('subscriber ready '+pattern,wait_text(log,'Nhan Ctrl+C'))
        subs.append((p,log))
    def publish(*args):
        p,log=start('publisher-'+('-'.join(args) or 'all'),PUB,args)
        p.wait(timeout=10)
        check('publisher exit '+str(args),p.returncode==0,text(log))
    publish()
    time.sleep(3)
    for (_,log),expected in zip(subs,[3,2,5,3]):
        check('routing count '+log.stem,text(log).count('Nhan:')==expected,text(log).count('Nhan:'))
    publish('dup');time.sleep(2)
    check('PT4a duplicate skipped',text(subs[0][1]).count('Bo qua trung lap:')==1)
    publish('v2');time.sleep(1)
    check('v2 compatible', 'v2.0' in text(subs[0][1]))
    before=[text(log).count('Nhan:') for _,log in subs]
    publish('order.created.v2');time.sleep(1)
    after=[text(log).count('Nhan:') for _,log in subs]
    check('PT1 star/hash',[a-b for a,b in zip(after,before)]==[0,0,1,1])
    for p,_ in subs:stop(p)
    p,log=start('pub-no-dedup',SUB,['order.*','--no-dedup'],{'Demo__QueueSuffix':'.verify'})
    check('no-dedup ready',wait_text(log,'Nhan Ctrl+C'))
    publish('dup');time.sleep(2)
    check('PT4b duplicate processed twice',text(log).count('Nhan:')==2 and 'Bo qua trung lap:' not in text(log))
    stop(p)

    api,_=start('submission',dll('Submission.Api'),['--urls','http://localhost:5200'])
    noti,notilog=start('notification',dll('Notification.Api'),['--urls','http://localhost:5300'])
    analytics,analyticslog=start('analytics',dll('Analytics.Worker'))
    wait_http('http://localhost:5200/');wait_http('http://localhost:5300/')
    check('analytics ready',wait_text(analyticslog,'Analytics.Worker dang nghe'))
    worker,workerlog=start('worker',dll('Grading.Worker'))
    check('worker ready',wait_text(workerlog,'Nhan Ctrl+C'))
    check('HTTP 1 API',request('http://localhost:5200/')[0]==200)
    check('HTTP 2 notification',request('http://localhost:5300/')[0]==200)
    id=post()
    check('MSSV submission id',id==68201,id)
    s,b=request(f'http://localhost:5200/api/submissions/{id}')
    check('HTTP 4 Processing',s==200 and json.loads(b)['status']=='Processing',b)
    n=wait_notification(id)
    check('HTTP 5 Graded',n['status']=='Graded' and n['score']==8,n)
    check('HTTP 6 404',request('http://localhost:5300/api/submissions/99999/notifications')[0]==404)
    check('HTTP 7 404',request('http://localhost:5200/api/submissions/99999')[0]==404)
    check('HTTP 8 malformed JSON',request('http://localhost:5200/api/submissions','POST','{ "assignmentId": 1, "studentId":')[0]==400)
    check('HTTP 9 negotiate',request('http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1','POST')[0]==200)
    check('empty fields 400',request('http://localhost:5200/api/submissions','POST',{'assignmentId':0,'studentId':'','answerText':''})[0]==400)
    client,clientlog=start('client',dll('Submission.RealtimeClient'))
    client.wait(timeout=25)
    check('SignalR end-to-end','SignalR: submission' in text(clientlog),text(clientlog))
    check('BT1 analytics both events','submission.received' in text(analyticslog) and 'submission.graded' in text(analyticslog))
    journal=dll('Notification.Api').parent/'notifications.jsonl'
    check('BT3 JSONL',journal.exists() and len(journal.read_text().splitlines())>=2)
    stop(noti)
    one=post();two=post();time.sleep(5)
    url='http://localhost:15672/api/queues/%2F/edusubmit.notifications.submission-graded'
    s,b=request(url);q=json.loads(b)
    # The management API updates sampled counters periodically.
    for _ in range(30):
        q=json.loads(request(url)[1])
        if q.get('messages_ready')==2:break
        time.sleep(.5)
    check('PT2 durable queue Ready=2 Consumers=0',q.get('messages_ready')==2 and q.get('consumers')==0,
        {k:q.get(k) for k in ['messages_ready','consumers']})
    noti,notilog=start('notification-restart',dll('Notification.Api'),['--urls','http://localhost:5300'])
    wait_http('http://localhost:5300/')
    check('PT2 replay',wait_notification(one)['status']=='Graded' and wait_notification(two)['status']=='Graded')
    stop(worker)
    worker,wronglog=start('worker-wrong-key',dll('Grading.Worker'),env={'Grading__RoutingKey':'submission.grade'})
    check('wrong worker ready',wait_text(wronglog,'Nhan Ctrl+C'))
    client,log=start('client-wrong-key',dll('Submission.RealtimeClient'))
    client.wait(timeout=25)
    check('PT3 wrong key timeout','Qua thoi gian cho thong bao' in text(log),text(log))
finally:
    for p,h in reversed(processes):
        if p.poll() is None:stop(p)
        h.close()
    (ROOT/'evidence/test-results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
