import hashlib,sys,json,os
from pathlib import Path
home=Path(os.environ['LOCALAPPDATA'])/'LethalX'
base=home/'bundle-cache/v36'
def verify(p,n,d):
 assert p.stat().st_size==int(n),p
 with p.open('rb') as f:
  h=hashlib.sha256()
  for data in iter(lambda:f.read(1048576),b''):h.update(data)
 assert h.hexdigest()==d.lower(),p
seen=0
for l in Path('index.txt').read_text(encoding='utf-8-sig').splitlines():
 x=l.split('|')
 if len(x)==9:
  verify(base/('61-'+x[3]+'.bundle'),x[4],x[5]);verify(base/(x[3]+'.bundle'),x[7],x[8]);seen+=1
for l in Path('tiles41.txt').read_text(encoding='utf-8-sig').splitlines():
 x=l.split('|');verify(base/('interiors-'+x[9]+'.base'),x[8],x[9]);seen+=1
assert seen==17
print('Verified',seen,'runtime cache files')
