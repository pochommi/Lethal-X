from inventory import *
import lz4.block
def raw(q):
 with q.open('rb') as f:
  head=f.read(128);i=head.index(b'\0',head.index(b'\0',12)+1)+1
  length,c,r,k=struct.unpack_from('>QIII',head,i)
  assert k==576 and c==r and length==q.stat().st_size
  f.seek((i+35)&~15);idx=f.read(c)
  f.seek((f.tell()+15)&~15)
  for j in range(struct.unpack_from('>I',idx,16)[0]):
   n,size,mode=struct.unpack_from('>IIH',idx,20+10*j)
   b=f.read(size)
   assert mode in (0,2)
   yield b if not mode else lz4.block.decompress(b,uncompressed_size=n)
  assert f.tell()==length
def build(r):
 old=original(r)
 q=P('new')/r[1]
 if not q.exists():subprocess.run(['target/release/celestix_cache.exe',path(r),q],check=True)
 return old,q
P('new').mkdir(exist_ok=True)
with concurrent.futures.ThreadPoolExecutor(3) as pool,open('index.tmp','w') as f:
 total=0
 for r,(old,q) in zip(rows,pool.map(build,rows)):
  found=sorted(clips(q));gc.collect()
  assert all(t==1 for _,t,_,_ in found)
  expected={x[0] for x in found}
  at=0
  for a,b in zip(raw(old),raw(q),strict=True):
   if a!=b:
    assert len(a)==len(b)
    for i,(x,y) in enumerate(zip(a,b)):
     if x!=y:
      assert (x,y)==(0,1)
      expected.remove(at+i)
   at+=len(a)
  assert not expected
  total+=len(found)
  print('|'.join(r[:4]+[str(q.stat().st_size),sha(q)]),file=f)
  print(r[1],total,flush=True)
P('index.tmp').replace('index.txt')
