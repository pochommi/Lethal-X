from scan import *
from pathlib import Path
src=next(P.rglob('wesleysweathers.weatherbundle'))
e=UnityPy.load(str(src));b=next(iter(e.files.values()));ids=[]
for o in e.objects:
 if o.type.name!='AudioClip':continue
 t=o.read()
 if t.m_LoadType==0 and t.m_CompressionFormat==1 and t.m_Length>=10:
  ids.append(o.path_id);t.m_LoadType=1;t.save()
out=Path('new')/src.name;out.write_bytes(b.save(packer='lz4'))
assert len(ids)>0 and sorted(ids)==sorted(o.path_id for o in UnityPy.load(str(out)).objects if o.path_id in ids and o.read().m_LoadType==1)
print(len(ids))
