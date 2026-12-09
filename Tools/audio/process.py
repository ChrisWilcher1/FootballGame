import json, os, sys, math, split
RAW='/home/user/audio_work/raw'; OUT='/home/user/audio_work/out/commentary'
B=json.load(open('batches.json')); L=json.load(open('ledger.json'))
only=sys.argv[1:] 
report={}
for b in B:
    if only and b['batch'] not in only: continue
    T=[l['text'] for l in b['lines']]
    res=[]
    for ti,sg in enumerate(L[b['batch']]):
        gid=sg.split('/')[1]; p=f'{RAW}/{gid}.mp3'
        if not os.path.exists(p): res.append(None); continue
        cuts,w=split.plan(p,T); res.append((cuts,w,p))
    durs=[[round(c[1]-c[0],2) for c in r[0]] if r and r[0] else None for r in res]
    # consistency between takes
    flags=[]
    if all(durs) and len(durs)==2:
        for i,(x,y) in enumerate(zip(*durs)):
            if abs(math.log(x/y))>0.45: flags.append(i)
    report[b['batch']]={'durs':durs,'worst':[r[1] if r else None for r in res],'flags':flags}
    os.makedirs(f"{OUT}/{b['voice']}",exist_ok=True)
    for ti,r in enumerate(res):
        if not r or not r[0]: continue
        outs=[f"{OUT}/{b['voice']}/{l['id']}_t{ti+1}.ogg" for l in b['lines']]
        split.export(r[2],r[0],outs)
    print(b['batch'],report[b['batch']],flush=True)
json.dump(report,open('split_report.json','w'),indent=1)
