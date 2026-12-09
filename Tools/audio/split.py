import sys, json, subprocess, re, math, os
def silences(path, db=-35, d=0.10):
    out=subprocess.run(['ffmpeg','-hide_banner','-i',path,'-af',f'silencedetect=noise={db}dB:d={d}','-f','null','-'],capture_output=True,text=True).stderr
    st=[float(x) for x in re.findall(r'silence_start: ([0-9.]+)',out)]
    en=[float(x) for x in re.findall(r'silence_end: ([0-9.]+)',out)]
    dur=float(re.search(r'Duration: (\d+):(\d+):([0-9.]+)',out).groups()[2]) + 60*int(re.search(r'Duration: (\d+):(\d+)',out).group(2))
    return list(zip(st,en)), dur
GW=6.0
def plan(path, texts, ref=None):
    sil,dur=silences(path)
    # speech start/end
    s0 = sil[0][1] if sil and sil[0][0]<0.05 else 0.0
    e0 = sil[-1][0] if sil and sil[-1][1]>dur-0.05 else dur
    cands=[(a,b) for a,b in sil if a>s0+0.2 and b<e0-0.2]
    n=len(texts)
    if n==1: return [(s0,e0)],0
    w=[len(re.sub(r'\[.*?\]','',t))+8 for t in texts]
    # expected segment lengths
    span=e0-s0; tot=sum(w)
    exp=[span*x/tot for x in w]
    if ref: exp=[span*x/sum(ref) for x in ref]
    # DP choose n-1 cuts from cands (ordered)
    m=len(cands)
    if m<n-1: return None, 'not enough gaps'
    INF=1e18
    pts=[(s0,s0)]+cands+[(e0,e0)]
    # dp[k][j]: min cost with k-th cut at pts j
    dp=[[INF]*(m+2) for _ in range(n+1)]; bk=[[-1]*(m+2) for _ in range(n+1)]
    dp[0][0]=0
    for k in range(1,n+1):
        for j in range(1,m+2):
            if (k==n)!=(j==m+1): continue
            for i in range(0,j):
                if dp[k-1][i]>=INF: continue
                seg=pts[j][0]-pts[i][1]
                if seg<=0.1: continue
                c=(math.log(seg/exp[k-1]))**2
                gap=pts[j][1]-pts[j][0]
                c-= GW*min(gap,0.8) if j<=m else 0
                if dp[k-1][i]+c<dp[k][j]: dp[k][j]=dp[k-1][i]+c; bk[k][j]=i
    if dp[n][m+1]>=INF: return None,'dp fail'
    cuts=[]; j=m+1
    for k in range(n,0,-1):
        i=bk[k][j]; cuts.append((pts[i][1],pts[j][0])); j=i
    cuts.reverse()
    worst=max(abs(math.log((b-a)/exp[i])) for i,(a,b) in enumerate(cuts))
    return cuts, worst
def export(path, segs, outpaths, pad=0.06):
    for (a,b),o in zip(segs,outpaths):
        a=max(0,a-pad); b=b+pad
        subprocess.run(['ffmpeg','-nostdin','-y','-v','error','-i',path,'-ss',f'{a:.3f}','-to',f'{b:.3f}',
          '-af','afade=t=in:d=0.01,areverse,afade=t=in:d=0.03,areverse,loudnorm=I=-16:TP=-1.5:LRA=11','-ar','44100','-ac','1','-c:a','libvorbis','-q:a','4',o],check=True)
