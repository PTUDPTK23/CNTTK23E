import subprocess,time,pathlib,json,urllib.request,base64
out=pathlib.Path('evidence');out.mkdir(exist_ok=True)
headers={'Authorization':'Basic '+base64.b64encode(b'guest:guest').decode(),'Content-Type':'application/json'}
def api(path,data=None):
 req=urllib.request.Request('http://127.0.0.1:15673/api/'+path,data=None if data is None else json.dumps(data).encode(),headers=headers)
 return json.load(urllib.request.urlopen(req,timeout=10))
def start(project,log):
 f=(out/log).open('w');p=subprocess.Popen(['dotnet',f'{project}/bin/Debug/net10.0/{project}.dll'],stdout=f,stderr=subprocess.STDOUT);return p,f
def client(*args):
 r=subprocess.run(['dotnet','Client/bin/Debug/net10.0/Client.dll',*args],capture_output=True,encoding='utf-8',timeout=12)
 return r.stdout
results=[];w,wf=start('Worker','advanced-worker.log');s,sf=start('Server','advanced-server.log')
try:
 time.sleep(2)
 r=client('VT01','0');assert 'Item code is required' in r;results.append(r)
 api('exchanges/%2F/amq.default/publish',{'properties':{},'routing_key':'workshop.materials','payload':'{invalid-json','payload_encoding':'string'})
 r=client('VT03','7');assert 'IssueId:' in r;results.append(r)
 time.sleep(1)
 log=(out/'advanced-worker.log').read_text();assert 'Invalid JSON:' in log and 'ItemCode: VT03 | Quantity: 7' in log
 q=None
 for _ in range(15):
  q=api('queues/%2F/workshop.materials')
  if q.get('messages')==0 and q.get('messages_unacknowledged')==0:break
  time.sleep(1)
 assert q.get('messages')==0 and q.get('messages_unacknowledged')==0,q
 results.append('PASS: malformed JSON rejected, next valid ticket consumed; Ready=0, Unacked=0.')
finally:
 s.terminate();w.terminate();s.wait();w.wait();sf.close();wf.close()
source=pathlib.Path('Server/MaterialGrpcService.cs');original=source.read_text()
try:
 source.write_text(original.replace('        string issueId =', '        await Task.Delay(5000, context.CancellationToken);\n        string issueId ='),encoding='utf-8')
 subprocess.run(['dotnet','build','Server','--no-restore'],check=True,capture_output=True)
 s,sf=start('Server','deadline-server.log');time.sleep(2)
 try:
  begin=time.monotonic();r=client('VT04','2');elapsed=time.monotonic()-begin
  assert '3 gi' in r and 2.5<elapsed<5,r
  results.append(f'PASS: deadline after {elapsed:.2f}s\n{r}')
 finally:s.terminate();s.wait();sf.close()
finally:
 source.write_text(original,encoding='utf-8')
 r=subprocess.run(['dotnet','build','Test02Starter.slnx','--no-restore'],capture_output=True,encoding='utf-8')
 results.append(r.stdout);assert r.returncode==0,r.stdout
(out/'advanced-results.log').write_text('\n'.join(results),encoding='utf-8')
print('\n'.join(results))
