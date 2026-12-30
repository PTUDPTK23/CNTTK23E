"""Verify actual configuration precedence with three isolated native processes."""
from pathlib import Path
import json,os,subprocess,time,urllib.request

root=Path(__file__).parent.resolve()
results=[]
for name,env_value,cli in [('appsettings.json',None,[]),('bien-moi-truong','bien-moi-truong',[]),('dong-lenh','bien-moi-truong',['--RunMode=dong-lenh'])]:
    env=dict(os.environ)
    env.pop('DEMO_RunMode',None)
    if env_value: env['DEMO_RunMode']=env_value
    with (root/f'evidence/config-{name}.log').open('w',encoding='utf-8') as log:
        p=subprocess.Popen(['dotnet','run','--no-build','--project','src/WebApi','--',*cli],cwd=root/'OpsDemo',env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            until=time.monotonic()+20
            while True:
                try:
                    with urllib.request.urlopen('http://localhost:5000/api/config',timeout=2) as r: data=json.load(r)
                    break
                except Exception:
                    if time.monotonic()>until: raise
                    time.sleep(.3)
            assert data['runMode']==name,data
            results.append(dict(environment=env_value,arguments=cli,response=data))
            print('PASS',name,json.dumps(data))
        finally:
            subprocess.run(['taskkill','/PID',str(p.pid),'/T','/F'],capture_output=True)
            p.wait(timeout=10)
(root/'evidence/config-priority.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
