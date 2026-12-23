from scan import P,UnityPy
from UnityPy.streams import EndianBinaryReader
from pathlib import Path
import gc,sys,hashlib
def convert(src):
 env=UnityPy.load(str(src));b=next(iter(env.files.values()))
 refs=set();raw={};changed={};savings=0
 for o in env.objects:
  if o.type.name=='Sprite':
   sp=o.read();refs.add(sp.m_RD.texture.path_id)
 for o in env.objects:
  if o.type.name!='Texture2D' or o.path_id in refs:continue
  t=o.read();s=t.m_StreamData
  if t.m_IsReadable or t.m_Width!=2048 or t.m_Height!=2048 or t.m_MipCount!=12 or t.m_TextureFormat not in (4,10,12) or s.size!=t.m_CompleteImageSize:continue
  key=s.path.split('/')[-1]
  if key not in raw:raw[key]=bytearray(b.files[key].bytes)
  n=2048*2048*{4:4,10:0.5,12:1}[t.m_TextureFormat];n=int(n)
  assert s.size>n and s.offset+s.size<=len(raw[key])
  # Reuse the authored mip chain, including tangent-space normals. Keep unrelated offsets stable.
  start=s.offset;end=start+s.size
  raw[key][start:start+n]=bytes(n)
  s.offset+=n;s.size-=n;t.m_Width//=2;t.m_Height//=2;t.m_MipCount-=1;t.m_CompleteImageSize=s.size
  changed[o.path_id]=hashlib.sha256(raw[key][s.offset:end]).digest()
  t.save();savings+=n
 assert changed
 for key,data in raw.items():
  reader=EndianBinaryReader(bytes(data));reader.flags=b.files[key].flags;b.files[key]=reader
 out=Path('new')/src.name;out.parent.mkdir(exist_ok=True)
 out.write_bytes(b.save(packer='lz4'))
 print(src.name,len(changed),savings,src.stat().st_size,out.stat().st_size,flush=True)
 ids={(o.path_id,o.type.name) for o in env.objects}
 del env,b,raw;gc.collect()
 check=UnityPy.load(str(out))
 assert ids=={(o.path_id,o.type.name) for o in check.objects}
 for o in check.objects:
  if o.path_id in changed:
   t=o.read();assert t.m_Width==1024 and t.m_MipCount==11 and hashlib.sha256(t.get_image_data()).digest()==changed[o.path_id]
 print('verified',out,flush=True)
for name in sys.argv[1:]:
 convert(next(p for p in P.rglob(name) if p.is_file()));gc.collect()

