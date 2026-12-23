import collections,sys,json
def report(file):
 rows=[s.rstrip('\n').split('\t') for s in open(file,encoding='utf-8-sig')]
 total=0;tex=collections.Counter();cnt=collections.Counter()
 for row in rows:
  if len(row)!=4:continue
  k,n,desc,name=row;cnt[k]+=1
  if k=='AudioClip' and desc.startswith('DecompressOnLoad Loaded'):
   a=desc.split();total+=int(a[2])*int(a[3])*2
  if k=='Texture2D':tex[name,desc.split()[0]]+=1
 print(file,cnt['Texture2D'],cnt['Mesh'],cnt['AudioClip'],round(total/1048576,1))
 return tex
base=report('warm.tsv')
for f in sys.argv[1:]:
 t=report(f)
 print('removed 2K',sum(n for (k,d),n in (base-t).items() if d=='2048'),'added 1K',sum(n for (k,d),n in (t-base).items() if d=='1024'))
 print('casino, bodies',t['Plane_Wallpaper_Normal','1024'],t['GirlBodyBase','1024'])
