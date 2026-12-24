import UnityPy, pathlib, numpy as np, etcpak,collections
for fn in ['wide/newship','two/melanieship2story']:
 e=UnityPy.load(fn);before=collections.Counter(o.type.name for o in e.objects)
 out=pathlib.Path(fn).name
 shadows=0
 for o in e.objects:
  if o.type.name=='Light':
   t=o.read()
   if t.m_Shadows.m_Type and t.m_GameObject.read().m_Name.startswith("Area Light"):
    t.m_Shadows.m_Type=0;t.save();shadows+=1
  if o.type.name=='Texture2D' and o.read().m_Name=='TipsPoster2':
   t=o.read();old=np.asarray(t.image).astype(float);st=t.m_StreamData
   resource=e.file.files[st.path.split('/')[-1]]
   raw=resource.bytes;pos=st.offset;start=pos;data=b''
   for i in range(t.m_MipCount):
    w=max(1,t.m_Width>>i);h=max(1,t.m_Height>>i)
    mip=np.frombuffer(raw,'uint8',count=w*h*4,offset=pos).reshape(h,w,4);pos+=w*h*4
    assert mip[:,:,3].min()==255
    arr=np.pad(mip,((0,-h%4),(0,-w%4),(0,0)),mode='edge')
    data+=etcpak.compress_bc1(arr.tobytes(),arr.shape[1],arr.shape[0])
   assert pos-start==st.size
   from UnityPy.streams import EndianBinaryReader
   e.file.files[st.path.split('/')[-1]]=EndianBinaryReader(raw[:start]+data+bytes(st.size-len(data))+raw[pos:])
   e.file.files[st.path.split("/")[-1]].flags=resource.flags
   print(st.size,len(data));st.size=t.m_CompleteImageSize=len(data);t.m_TextureFormat=10;t.save()
 pathlib.Path(out).write_bytes(e.file.save(packer='lz4'))
 check=UnityPy.load(out)
 assert before==collections.Counter(o.type.name for o in check.objects) and set(check.container)==set(e.container)
 for o in check.objects:
  if o.type.name=='Texture2D':
   t=o.read();img=t.image
   if t.m_Name=='TipsPoster2':
    err=np.abs(old-np.asarray(img)).mean();print('error',err);assert err<7
 if fn.startswith('two'):
  assert shadows==12
  for k in ['ShipInside','ShipInsideWider','ShipCatwalk0','ShipWiderCatwalk0']:assert ('assets/melanie2storyship/prefab/'+k.lower()+'.prefab') in check.container
 print(out,shadows,len(check.container))

