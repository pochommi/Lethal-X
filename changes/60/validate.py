from scan import *
from pathlib import Path
import hashlib
for name in ['sellbodies','thing','shipupgrades','wesleysweathers.weatherbundle']:
 old=UnityPy.load(str(next(p for p in P.rglob(name) if p.is_file())))
 new=UnityPy.load(str(Path('new')/name))
 a={o.path_id:o for o in old.objects};b={o.path_id:o for o in new.objects}
 assert a.keys()==b.keys()
 changed=0
 for key,obj in a.items():
  nxt=b[key]
  assert obj.type==nxt.type
  if obj.get_raw_data()==nxt.get_raw_data():continue
  assert obj.type.name in ('Texture2D','AudioClip')
  t=obj.read();u=nxt.read()
  if obj.type.name=='Texture2D':
   n=t.m_CompleteImageSize-u.m_CompleteImageSize
   assert n>0 and t.get_image_data()[n:]==u.get_image_data() and u.m_Width==1024
  else:
   assert t.m_LoadType==0 and u.m_LoadType==1 and t.m_Resource==u.m_Resource
  changed+=1
 print(name,len(a),changed,flush=True)
 del old,new,a,b;gc.collect()
