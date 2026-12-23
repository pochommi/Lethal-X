import os,pathlib,sys,gc,json
sys.path.insert(0,"../tune36/py")
import UnityPy
P=pathlib.Path(os.environ['LOCALAPPDATA'])/'LethalX/profiles/CelestiX v80/BepInEx/plugins'
def scan():
 for p in sorted(P.rglob('*'),key=lambda p:-p.stat().st_size):
  if not p.is_file() or p.stat().st_size<300000 or p.name.endswith('.lethalbundle'):continue
  with p.open('rb') as f:
   if f.read(7)!=b'UnityFS':continue
  try:
   env=UnityPy.load(str(p));rows=[]
   for obj in env.objects:
    if obj.type.name!='Texture2D':continue
    t=obj.read()
    rows.append([t.m_Name,t.m_Width,t.m_Height,t.m_TextureFormat,t.m_IsReadable,t.m_CompleteImageSize,t.m_StreamData.size,t.m_MipCount,obj.path_id])
   print(json.dumps([str(p.relative_to(P)),rows]),flush=True)
   del env;gc.collect()
  except Exception as e:print(p.name,str(e)[:80],file=sys.stderr)
if __name__=='__main__':scan()
