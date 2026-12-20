import UnityPy,ctypes as C,sys,pathlib,struct,copy,hashlib,gc,os
from UnityPy.classes import PPtr
from UnityPy.classes.generated import AssetInfo
dll=C.CDLL('./split.dll')
dll.isolate_mesh.argtypes=[C.c_char_p,C.c_size_t,C.POINTER(C.c_int64),C.c_size_t]
out=pathlib.Path('tiles'); out.mkdir(exist_ok=True)
def digest(b):return hashlib.sha256(b).hexdigest()
def process(path):
 src=digest(path.read_bytes())
 e=UnityPy.load(str(path)); root=e.file
 bundle=next(o for o in e.objects if o.type.name=='AssetBundle')
 a=bundle.read(); sf=bundle.assets_file
 scripts={o.path_id:o.read().m_ClassName for o in e.objects if o.type.name=='MonoScript'}
 nodes={};parents={};net=set();tiles=set();flow=[]
 def read64(b,i):return struct.unpack_from('<q',b,i)[0]
 for o in e.objects:
  if o.type.name=='Transform':
   b=o.get_raw_data();go=read64(b,4);nodes[o.path_id]=go;parents[go]=read64(b,-8)
  if o.type.name=='MonoBehaviour':
   b=o.get_raw_data()
   if len(b)<28:continue
   name=scripts.get(read64(b,20))
   if name=='DungeonFlow':
    n=struct.unpack_from('<I',b,28)[0];flow.append(b[32:32+n].decode())
   if name=='Tile':tiles.add(read64(b,4))
   if name=='NetworkObject':net.add(read64(b,4))
 def eligible(go):
  tile=False
  while go:
   if go in net:return False
   if go in tiles:tile=True
   go=nodes.get(parents.get(go))
  return tile
 used=set();blocked=set()
 for o in e.objects:
  if o.type.name!='MeshFilter' or o.byte_size!=24:continue
  b=o.get_raw_data()
  (used if eligible(read64(b,4)) else blocked).add(read64(b,16))
 if not flow:raise ValueError('flow '+path.name)
 meshes={o.path_id:o for o in e.objects if o.type.name=='Mesh'}
 f=used-blocked
 ids=sorted(i for i in f&meshes.keys() if meshes[i].byte_size>4096)
 raw=b''.join(o.get_raw_data() for o in e.objects if o.type.name not in ['MeshFilter','AssetBundle'])
 v=(C.c_int64*len(ids))(*ids)
 ids=list(v[:dll.isolate_mesh(raw,len(raw),v,len(ids))]);del raw
 ids=[i for i in ids if not meshes[i].read().m_StreamData.size]
 if not ids:print('no meshes',path.name,flush=True);return
 old={i:meshes[i].get_raw_data() for i in ids}
 base=min((o for i,o in meshes.items() if i not in old and not o.read().m_StreamData.size),key=lambda o:o.byte_size)
 if base.byte_size>4096:raise ValueError('large proxy')
 proxy=base.get_raw_data();start=4+((struct.unpack_from('<I',proxy)[0]+3)&~3)
 key=src[:10]
 names={}
 for j,i in enumerate(ids):
  name='lx29_'+key+'_'+str(j)
  names[i]=name
  meshes[i].set_raw_data(struct.pack('<I',len(name))+name.encode()+b'\0'*(-len(name)%4)+proxy[start:])
 expected={o.path_id:digest(o.get_raw_data()) for o in e.objects if o.path_id not in old}
 main=root.save(packer='lz4')
 # Separate internal file identity, only the mesh data and the AssetBundle directory.
 cab='CAB-'+digest(('lx29'+src).encode())[:32]
 root.files={cab:sf}
 sf.name=cab
 sf.objects={bundle.path_id:bundle,**{i:meshes[i] for i in ids}}
 a.m_Name=a.m_AssetBundleName='lx29_'+key
 a.m_Dependencies=[];a.m_Container=[];a.m_PreloadTable=[]
 for j,i in enumerate(ids):
  meshes[i].set_raw_data(old[i])
  ptr=PPtr(m_FileID=0,m_PathID=i,assetsfile=sf)
  a.m_Container.append((names[i],AssetInfo(asset=ptr,preloadIndex=j,preloadSize=1)))
  a.m_PreloadTable.append(ptr)
 a.m_Container.sort(key=lambda x:x[0]);a.save()
 side=root.save(packer='lz4')
 verify=UnityPy.load(main); obj={o.path_id:o for o in verify.objects}
 assert len(obj)==len(expected)+len(ids)
 assert all(digest(obj[i].get_raw_data())==h for i,h in expected.items())
 assert all(obj[i].read().m_Name==names[i] for i in ids)
 sub=UnityPy.load(side); subdir=next(o.read() for o in sub.objects if o.type.name=='AssetBundle')
 assert len(subdir.m_Container)==len(ids)
 assert all(n==names[t.asset.m_PathID] and t.asset.deref().get_raw_data()==old[t.asset.m_PathID] for n,t in subdir.m_Container)
 (out/(key+'.base')).write_bytes(main);(out/(key+'.decor')).write_bytes(side)
 print('|'.join([path.name,src,key,digest(main),digest(side),','.join(flow),str(len(ids)),str(sum(map(len,old.values())))]),flush=True)
for p in sorted(pathlib.Path(sys.argv[1]).rglob('*.lethalbundle')):
 if len(sys.argv)>2 and sys.argv[2] not in p.name:continue
 process(p);gc.collect()

