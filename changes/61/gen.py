import sys,pathlib,os,struct,re,json,gc
sys.path.insert(0,'../tune36/py')
import UnityPy
P=pathlib.Path
home=P(os.environ['LOCALAPPDATA'])/'LethalX'
plug=home/'profiles/CelestiX v80/BepInEx/plugins'
loaded={n for k,_,d,n in (s.rstrip('\n').split('\t',3) for s in open('../art60/final.tsv',encoding='utf-8-sig')) if k=='AudioClip' and d.startswith('DecompressOnLoad Loaded') and n}
def lines(name):return [l.split('|') for l in P(name).read_text(encoding='utf-8-sig').splitlines() if l]
tiles=lines('tiles41.txt')
paths=[plug/'CelestiX-Memory/tiles'/(t[2]+'.base') for t in tiles]
paths += [plug/x[0]/x[1] for x in lines("index.txt") if x[1] in ('infernis.lethalbundle','enemyvariants.lethalbundle','asteroid13.lethalbundle','atlantica.lethalbundle')]
edits={}
for path in paths:
 f='tile_offsets.rs' if path.suffix=='.base' else 'offsets.rs'
 text=P('src',f).read_text()
 pat=r'"'+re.escape(path.name)+r'" => &\[([0-9, ]*)\]'
 match=re.search(pat,text)
 old=set(map(int,match[1].split(', '))) if match else set()
 env=UnityPy.load(str(path));added=[]
 for obj in env.objects:
  if obj.type.name!='AudioClip':continue
  t=obj.read()
  if t.m_Name not in loaded or t.m_Length<2 or t.m_LoadType!=0 or t.m_CompressionFormat!=1:continue
  raw=obj.get_raw_data();pos=(struct.unpack_from('<I',raw)[0]+7)&~3
  assert struct.unpack_from('<iii',raw,pos)==(0,t.m_Channels,t.m_Frequency)
  at=obj.byte_start+pos
  if at not in old:added.append(at)
 if added:
  assert match,path.name
  first,last=match.span(1)
  P('src',f).write_text(text[:first]+', '.join(map(str,sorted(old|set(added))))+text[last:])
  edits[path.name]=[str(path),len(added)]
  print(path.name,len(added),flush=True)
 del env;gc.collect()
P('edits.json').write_text(json.dumps(edits))
