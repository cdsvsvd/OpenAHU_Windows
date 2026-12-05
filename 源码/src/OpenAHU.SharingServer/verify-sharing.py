import subprocess,time,json,ssl,urllib.request,urllib.error,secrets,pathlib
from cryptography.hazmat.primitives.serialization import pkcs12,Encoding
root=pathlib.Path.cwd();folder=root/'sharing-verification-data';folder.mkdir(exist_ok=True)
p=subprocess.Popen([str(root/'publish-sharing/OpenAHU.SharingServer.exe'),'--Port','18444','--DataDirectory',str(folder),'--AdvertiseHost','127.0.0.1'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
try:
 for _ in range(80):
  if (folder/'sharing-server.json').exists():break
  time.sleep(.1)
 time.sleep(.5)
 _,cert,_=pkcs12.load_key_and_certificates((folder/'server.pfx').read_bytes(),None)
 ctx=ssl.create_default_context(cadata=cert.public_bytes(Encoding.PEM).decode());ctx.check_hostname=False
 def req(path,data=None,token=None,status=200):
  r=urllib.request.Request('https://127.0.0.1:18444'+path,data=None if data is None else json.dumps(data).encode(),headers={'Content-Type':'application/json',**({'Authorization':'Bearer '+token} if token else {})})
  try:
   with urllib.request.urlopen(r,context=ctx) as v:code=v.status;result=json.load(v)
  except urllib.error.HTTPError as e:code=e.code;result=json.load(e)
  assert code==status,(path,code,result)
  return result
 def user():
  identity=secrets.token_hex(32);secret=secrets.token_hex(32);data=req('/v1/register',{'Identity':identity,'Secret':secret});assert len(data['code'])==7 and data['code'].isdigit();return identity,secret,data['code']
 a,b,c=user(),user(),user();assert len({a[2],b[2],c[2]})==3
 schedule={'Courses':[],'StartDate':'2026-09-01','TermName':'fixture'}
 for u in [a,b,c]:req('/v1/publish',{'Allowed':True,'Schedule':schedule},u[1])
 req('/v1/bind',{'Code':a[2]},a[1],400)
 req('/v1/bind',{'Code':b[2]},a[1]);req('/v1/bind',{'Code':b[2]},c[1],409)
 req('/v1/bind',{'Code':c[2]},a[1],409)
 req('/v1/partner',token=a[1]);req('/v1/partner',token=b[1])
 req('/v1/partner',token='invalid',status=401)
 req('/v1/publish',{'Allowed':False,'Schedule':schedule},b[1]);req('/v1/partner',token=a[1],status=403)
 req('/v1/unbind',{},a[1]);req('/v1/publish',{'Allowed':True,'Schedule':schedule},b[1]);req('/v1/bind',{'Code':b[2]},c[1])
 assert req('/v1/register',{'Identity':a[0],'Secret':a[1]})['code']==a[2]
 p.terminate();p.wait()
 p=subprocess.Popen([str(root/'publish-sharing/OpenAHU.SharingServer.exe'),'--Port','18444','--DataDirectory',str(folder),'--AdvertiseHost','127.0.0.1'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
 time.sleep(1)
 assert req('/v1/register',{'Identity':a[0],'Secret':a[1]})['code']==a[2]
 req('/v1/partner',token=c[1])
 assert a[1] not in (folder/'members.json').read_text()
 print('PASS restart retains code and pairing; plaintext client secret not stored')
 print('PASS unique 7-digit codes, default deny, mutual pairing, one-to-one conflict, no self-binding, authentication, revocation, unbinding and code persistence')
finally:p.terminate();p.wait()
