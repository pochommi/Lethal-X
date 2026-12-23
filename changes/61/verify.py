import json,pathlib,subprocess,hashlib,sys,gc,struct
sys.path.insert(0,'../tune36/py')
import UnityPy
P=pathlib.Path
def rows(n):return [l.split('|') for l in P('../perf55',n).read_text(encoding='utf-8-sig').splitlines() if l]
idx=rows('index.txt');tiles=rows('tiles41.txt')
P('out').mkdir(exist_ok=True)
for name,(src,n) in json.load(open('edits.json')).items():
 out=P('out')/name
 if not out.exists():subprocess.run(['target/release/repack41.exe',src,str(out)],check=True)
 h=hashlib.sha256(out.read_bytes()).hexdigest().upper()
 if name.endswith('.base'):
  row=next(x for x in tiles if x[2]+'.base'==name)
  row[8:11]=[str(out.stat().st_size),h.lower(),str(int(row[10])+n)]
 else:
  row=next(x for x in idx if x[1]==name)
  row[4:]=[str(out.stat().st_size),h,'61']
 a=UnityPy.load(src);b=UnityPy.load(str(out));refs={o.path_id:o for o in a.objects};count=0
 for obj in b.objects:
  orig=refs.pop(obj.path_id)
  if obj.get_raw_data()==orig.get_raw_data():continue
  assert obj.type.name=='AudioClip' and orig.read().m_LoadType==0 and obj.read().m_LoadType==1
  data=bytearray(orig.get_raw_data());data[(struct.unpack_from('<I',data)[0]+7)&~3]=1
  assert data==obj.get_raw_data()
  count+=1
 assert not refs and count>=n
 print(name,n,count,flush=True)
 del a,b;gc.collect()
for name,lines in [('tiles41.txt',tiles),('index.txt',idx)]:P(name).write_text(''.join('|'.join(x)+'\n' for x in lines))
