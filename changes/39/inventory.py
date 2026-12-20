import os,pathlib,hashlib,subprocess,concurrent.futures,sys,gc,struct
sys.path.insert(0,'py')
import UnityPy
P=pathlib.Path
base=P(os.getenv('LOCALAPPDATA'))/'LethalX'
rows=[x.split('|') for x in P('../memory26/index.txt').read_text(encoding='utf-8-sig').splitlines()]
def sha(p):
 h=hashlib.sha256()
 with p.open('rb') as f:
  for b in iter(lambda:f.read(1048576),b''): h.update(b)
 return h.hexdigest().upper()
def path(r):return base/'profiles/CelestiX v80/BepInEx/plugins'/r[0]/r[1]
def original(r):
 p=path(r)
 assert sha(p)==r[3],p
 q=base/'bundle-cache/v1'/(r[3]+'.bundle')
 if not q.exists():
  q=P('old')/r[1]
  if not q.exists():subprocess.run(['original.exe',p,q],check=True)
 assert sha(q)==r[5],q
 return q
def clips(q):
 e=UnityPy.load(str(q))
 bundle=next(iter(e.files.values()))
 data=next(iter(bundle.files.values()))
 for o in e.objects:
  if o.type.name!='AudioClip':continue
  c=o.read()
  if c.m_CompressionFormat!=1 or c.m_Length<10 or c.m_LoadType==2:continue
  assert o.assets_file is data
  b=o.get_raw_data()
  off=(struct.unpack_from('<I',b)[0]+7)&~3
  assert struct.unpack_from('<iii',b,off)==(c.m_LoadType,c.m_Channels,c.m_Frequency)
  yield o.byte_start+off,c.m_LoadType,c.m_Length*c.m_Channels*c.m_Frequency*2,c.m_Resource.m_Size
if __name__=='__main__':
 P('old').mkdir(exist_ok=True)
 with concurrent.futures.ThreadPoolExecutor(3) as pool,open('src/offsets.rs','w') as f:
  print('fn offsets(name:&str)-> &\'static [usize] { match name {',file=f)
  for r,q in zip(rows,pool.map(original,rows)):
   a=sorted(clips(q));gc.collect()
   assert all(x[1]==0 for x in a)
   if a: print('"'+r[1]+'" => &'+str([x[0] for x in a])+',',file=f)
   print(r[1],len(a),int(sum(x[2] for x in a)),sum(x[3] for x in a),flush=True)
  print('_=> &[] } }',file=f)
