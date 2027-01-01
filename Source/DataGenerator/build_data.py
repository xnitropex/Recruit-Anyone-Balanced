"""Generate the standalone mod from the user-provided Recruit ANYONE v1 data.
Keeps original record identities, changes only the recruitment paths and adds refusal lines.
"""
import copy, struct, zipfile, pathlib, sys, json
from inspect_mod import parse, Reader
P = pathlib.Path

def i(n): return struct.pack('<i',n)
def u(n): return struct.pack('<I',n)
def s(v):
 b=v.encode('utf-8');return i(len(b))+b

def encode_record(r):
 b=i(r['type'])+i(r['num'])+s(r['name'])+s(r['id'])+u(r['flags'])
 for props,fmt in zip(r['props'],['?','f','i','3f','4f','s','s']):
  b+=i(len(props))
  for k,v in props.items(): b+=s(k)+(s(v) if fmt=='s' else struct.pack('<'+fmt,*v))
 b+=i(len(r['refs']))
 for k,refs in r['refs'].items():
  b+=s(k)+i(len(refs))
  for target,values in refs: b+=s(target)+struct.pack('<iii',*values)
 b+=i(len(r['inst']))
 for id,target,pose,states in r['inst']:
  b+=s(id)+s(target)+struct.pack('<7f',*pose)+i(len(states))+b''.join(map(s,states))
 # Preserve original legacy size field when zero; otherwise calculate byte size.
 size=0 if r.get('original',b'\x01')[:4]==b'\0'*4 else len(b)+4
 return u(size)+b

CONDITION=984521
GUARDED_ACTION=984522
REFUSAL_EFFECT=984523
PATHS=[('4998393','4998398','4998399',18),('4998452','4998453','4998454',3),('4998440','4998441','4998450',3)]
SUFFIX='-Recruit Anyone.mod'
NEW_SUFFIX='-Recruit Anyone Balanced.mod'
DIALOGUE_KEYS=[('join','refuse'),('appearance_join','appearance_refuse'),('surgeon_join','surgeon_refuse')]

# Edit dialogue_texts.json to customize the response pools without modifying the DLL.
DIALOGUES=json.loads(P(__file__).with_name('dialogue_texts.json').read_text(encoding='utf-8'))
assert set(DIALOGUES)=={k for pair in DIALOGUE_KEYS for k in pair}
for key,lines in DIALOGUES.items():
 assert isinstance(lines,list) and lines and len(lines)==len(set(lines)),key
 assert all(isinstance(line,str) and line.strip() and len(line.encode('utf-8'))<=4096 for line in lines),key

def set_texts(record,key):
 props=record['props'][5]
 for field in list(props):
  if field.startswith('text') and field[4:].isdigit():del props[field]
 for i,line in enumerate(DIALOGUES[key]): props[f'text{i}']=line


def build(src: bytes):
 header,next_id,records=parse(src)
 assert len(records)==700
 # Whole-file binary serializer check before making changes.
 for r in records: assert encode_record(r)==r['original'],r['id']
 original={r['id']:r['original'] for r in records}
 byid={r['id']:r for r in records}
 next_id=max(next_id+1,4998460)
 def add(typ,name):
  nonlocal next_id
  r={'type':typ,'num':0,'name':name,'id':str(next_id)+NEW_SUFFIX,'flags':16,
     'props':[{} for _ in range(7)],'refs':{},'inst':[]}
  next_id+=1
  records.append(r);byid[r['id']]=r
  return r
 def new_condition():
  r=add(31,'DIALOG_ACTION')
  r['props'][2].update({'compare by':(0,), 'condition name':(CONDITION,), 'tag':(-1,), 'who':(1,)})
  r['props'][5]['stringvar']=''
  return r['id']
 def new_refusal(key):
  line=add(19,'DIALOGUE_LINE')
  line['props'][1].update({'chance permanent':(100.0,), 'chance temporary':(100.0,)})
  line['props'][2].update({'repetition limit':(0,), 'score bonus':(0,), 'speaker':(0,), 'target is type':(0,)})
  set_texts(line,key)
  line['refs']['conditions']=[(new_condition(),(0,0,0))]
  effect=add(31,'DIALOG_ACTION');effect['props'][2]['action name']=(REFUSAL_EFFECT,)
  line['refs']['effects']=[(effect['id'],(0,0,0))]
  return line
 changed=set()
 for (parent_id,success_id,effect_id,original_action),(success_key,refuse_key) in zip(PATHS,DIALOGUE_KEYS):
  parent,success,effect=(byid[k+SUFFIX] for k in (parent_id,success_id,effect_id))
  assert parent['refs']['lines']==[(success['id'],(0,0,0))]
  assert success['refs']['effects']==[(effect['id'],(0,0,0))]
  assert effect['props'][2]['action name']==(original_action,)
  assert not success['refs'].get('conditions')
  success['refs']['conditions']=[(new_condition(),(1,0,0))]
  set_texts(success,success_key)
  effect['props'][2]['action name']=(GUARDED_ACTION,)
  refusal=new_refusal(refuse_key)
  parent['refs']['lines'].append((refusal['id'],(0,0,0)))
  changed.update((parent['id'],success['id'],effect['id']))
 # Original recruit effects removed across all records, so a missing DLL cannot recruit via these paths.
 assert not any(r['props'][2].get('action name') in [(18,),(3,)] for r in records if r['type']==31)
 # Rebuild metadata with core dependencies only, keep original author attribution and file IDs.
 rd=Reader(header);version=rd.i();author=rd.s();old_description=rd.s();deps=rd.s();refs=rd.s();tail=header[rd.p:]
 assert 'Recruit Anyone' not in deps and not refs
 description=("Recruit Anyone Balanced — private Meitou 0.60.0–0.61.0 variant. Original Recruit ANYONE v1 by SureI'llHaveIt. "
              "Both the speaking player's stored Strength and Melee Attack must strictly exceed the prisoner's. "
              "All original recruitment options are guarded; requires matching RecruitStatChecker code mod. "
              "Disable the original Recruit ANYONE and any previous recruitment stat patches. Includes varied roleplay acceptance/refusal dialogue. Other original mod data is unchanged.\r\n\r\n"+old_description)
 header=i(version)+s(author+'; balanced variant')+s(description)+s(deps)+s(refs)+tail
 out=i(17)+u(len(header))+header+i(next_id)+i(len(records))+b''.join(encode_record(r) for r in records)
 # Read back, validate ID uniqueness and unchanged bytes for every untouched record.
 _,new_next,check=parse(out);d={r['id']:r for r in check};assert len(d)==len(check)==712
 assert new_next==next_id
 for id,raw in original.items():
  if id not in changed:assert d[id]['original']==raw,id
  else: assert d[id]['original']!=raw,id
 for (parent_id,success_id,effect_id,_),(success_key,refuse_key) in zip(PATHS,DIALOGUE_KEYS):
  parent,success,effect=(d[k+SUFFIX] for k in (parent_id,success_id,effect_id))
  kids=parent['refs']['lines']; assert len(kids)==2 and kids[0][0]==success['id']
  refusal=d[kids[1][0]];assert refusal['props'][2]['speaker']==(0,)
  assert [success['props'][5][f'text{i}'] for i in range(len(DIALOGUES[success_key]))]==DIALOGUES[success_key]
  assert [refusal['props'][5][f'text{i}'] for i in range(len(DIALOGUES[refuse_key]))]==DIALOGUES[refuse_key]
  for line,want in [(success,1),(refusal,0)]:
   ref=line['refs']['conditions'][0];assert ref[1]==(want,0,0)
   cond=d[ref[0]];assert cond['props'][2]['condition name']==(CONDITION,) and cond['props'][2]['who']==(1,)
  assert effect['props'][2]['action name']==(GUARDED_ACTION,)
  ref_effect=d[refusal['refs']['effects'][0][0]];assert ref_effect['props'][2]['action name']==(REFUSAL_EFFECT,)
 assert len(changed)==9
 print(f'PASS: {len(original)} original records; {len(changed)} altered; {len(check)-len(original)} added; {len(original)-len(changed)} untouched byte-identical.')
 print('PASS: all three recruit effects replaced with guarded effects; exclusive conditions and refusal paths verified.')
 return out

if __name__=='__main__':
 source=P(sys.argv[1]);dest=P(sys.argv[2]);
 if source.suffix.lower()=='.zip':
  with zipfile.ZipFile(source) as z: data=z.read('Recruit Anyone/Recruit Anyone.mod')
 else:data=source.read_bytes()
 dest.write_bytes(build(data));print('Wrote',dest)
