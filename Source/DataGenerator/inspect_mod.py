import struct,zipfile,collections,json,sys
from pathlib import Path
class Reader:
 def __init__(self,b): self.b=b;self.p=0
 def take(self,n):
  assert 0<=n<=len(self.b)-self.p,(n,self.p)
  x=self.b[self.p:self.p+n];self.p+=n;return x
 def unpack(self,f): return struct.unpack('<'+f,self.take(struct.calcsize('<'+f)))
 def i(self): return self.unpack('i')[0]
 def u(self): return self.unpack('I')[0]
 def s(self): return self.take(self.i()).decode('utf-8')
 def count(self):
  n=self.i();assert 0<=n<=100000,(self.p,n);return n
 def record(self):
  start=self.p;size=self.u();typ=self.i();num=self.i();name=self.s();id=self.s();flags=self.u()
  props=[]
  for t in ['?','f','i','3f','4f','s','s']:
   p={}
   for _ in range(self.count()):
    k=self.s();p[k]=self.s() if t=='s' else self.unpack(t)
   props.append(p)
  refs={}
  for _ in range(self.count()):
   k=self.s();refs[k]=[(self.s(),self.unpack('iii')) for _ in range(self.count())]
  inst=[]
  for _ in range(self.count()): inst.append((self.s(),self.s(),self.unpack('7f'),[self.s() for _ in range(self.count())]))
  assert size in [0,self.p-start],(size,self.p-start,id)
  return {'type':typ,'num':num,'name':name,'id':id,'flags':flags,'props':props,'refs':refs,'inst':inst,'original':self.b[start:self.p]}
def parse(b):
 r=Reader(b);assert r.i()==17;header=r.take(r.u());nextid=r.i();records=[r.record() for _ in range(r.count())];assert r.p==len(b),(r.p,len(b));return header,nextid,records
if __name__=='__main__':
 with zipfile.ZipFile('upload/Recruit Anyone.zip') as z: b=z.read('Recruit Anyone/Recruit Anyone.mod')
 h,n,rs=parse(b);print('record counts:',collections.Counter(x['type'] for x in rs));d={x['id']:x for x in rs};print('duplicates',len(rs)-len(d))
 def show(x):
  v={k:v for k,v in x.items() if k not in ('original','inst')}; print(json.dumps(v))
 start=[x for x in rs if x['name']=='__RecruitALL'];assert len(start)==1
 visited=set()
 def walk(x,depth=0):
  if x['id'] in visited:return
  visited.add(x['id']); print('  '*depth,end='');show(x)
  for k,refs in x['refs'].items():
   if k in ('dialogs','lines','conditions','effects'):
    for id,_ in refs:
     if id in d:walk(d[id],depth+1)
 for x in start:walk(x)
 print('Non-character records:')
 for x in rs:
  if x['type'] not in [0] and x['id'] not in visited:
   if any(x['props']) or x['type'] not in [0]:print(x['type'],x['id'],x['name'],list(x['refs']))
