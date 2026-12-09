import json, math, split, sys
RAW='/home/user/audio_work/raw'; OUT='/home/user/audio_work/out/commentary'
B={b['batch']:b for b in json.load(open('batches.json'))}; L=json.load(open('ledger.json'))
fix=json.loads(sys.argv[1])  # {batch: ref_take_index}
for name,ref in fix.items():
    b=B[name]; T=[l['text'] for l in b['lines']]
    paths=[f"{RAW}/{sg.split('/')[1]}.mp3" for sg in L[name]]
    rc,_=split.plan(paths[ref],T); rd=[y-x for x,y in rc]
    o=1-ref
    oc,w=split.plan(paths[o],T,ref=rd); od=[y-x for x,y in oc]
    bad=[i for i,(x,y) in enumerate(zip(rd,od)) if abs(math.log(x/y))>0.45]
    print(name,[round(x,2) for x in rd],[round(x,2) for x in od],'bad',bad)
    outs=[f"{OUT}/{b['voice']}/{l['id']}_t{o+1}.ogg" for l in b['lines']]
    split.export(paths[o],oc,outs)
