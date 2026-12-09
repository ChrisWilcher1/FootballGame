import numpy as np, scipy.io.wavfile as wf, subprocess, os
SR=44100; OUT='/home/user/audio_work/out/ui'; os.makedirs(OUT,exist_ok=True)
def env(n,a=0.003,d=0.1):
    t=np.arange(n)/SR; e=np.minimum(1,t/a)*np.exp(-t/d); return e
def tone(f,dur,d=0.08,shape='sine',a=0.002):
    n=int(SR*dur); t=np.arange(n)/SR
    w=np.sin(2*np.pi*f*t) if shape=='sine' else np.sign(np.sin(2*np.pi*f*t))*0.4+0.6*np.sin(2*np.pi*f*t)
    return w*env(n,a,d)
def glide(f0,f1,dur,d=0.15):
    n=int(SR*dur); t=np.arange(n)/SR; f=np.geomspace(f0,f1,n); ph=2*np.pi*np.cumsum(f)/SR
    return np.sin(ph)*env(n,0.004,d)
def noise(dur,d=0.05,lp=None,hp=None):
    from scipy.signal import butter,sosfilt
    n=int(SR*dur); x=np.random.default_rng(3).standard_normal(n)
    if hp: x=sosfilt(butter(2,hp,'hp',fs=SR,output='sos'),x)
    if lp: x=sosfilt(butter(2,lp,'lp',fs=SR,output='sos'),x)
    return x/np.max(np.abs(x))*env(n,0.002,d)
def mix(*parts):
    n=max(len(p[1])+int(p[0]*SR) for p in parts); y=np.zeros(n)
    for off,s in parts: o=int(off*SR); y[o:o+len(s)]+=s
    return y
def save(name,y):
    y=y/np.max(np.abs(y))*0.7; p=f'/tmp/{name}.wav'
    wf.write(p,SR,(y*32767).astype(np.int16))
    subprocess.run(['ffmpeg','-nostdin','-y','-v','error','-i',p,'-c:a','libvorbis','-q:a','5',f'{OUT}/{name}.ogg'],check=True)
save('ui_tap', mix((0,tone(1800,0.06,0.012)),(0,noise(0.03,0.006,hp=3000)*0.3)))
save('ui_select', mix((0,tone(880,0.12,0.04)),(0.05,tone(1320,0.15,0.05))))
save('ui_confirm', mix((0,tone(660,0.2,0.06)),(0.07,tone(990,0.2,0.07)),(0.14,tone(1320,0.3,0.12)),(0,noise(0.08,0.02,hp=4000)*0.2)))
save('ui_back', mix((0,tone(990,0.12,0.04)),(0.06,tone(660,0.18,0.06))))
save('ui_error', mix((0,tone(220,0.18,0.08,'sq')),(0.1,tone(196,0.22,0.1,'sq'))))
save('ui_whoosh', noise(0.45,0.18,lp=3000,hp=300)*np.sin(np.linspace(0,np.pi,int(SR*0.45))))
save('ui_play_call', mix((0,noise(0.06,0.01,hp=2000)*0.5),(0,tone(140,0.25,0.08)),(0.02,glide(400,1200,0.2,0.08)*0.5)))
save('ui_score_tick', tone(2400,0.05,0.01))
save('ui_hike_ready', mix((0,tone(523,0.15,0.05)),(0.12,tone(784,0.25,0.1))))
save('ui_reward', mix(*[(i*0.07,tone(f,0.3,0.12)) for i,f in enumerate([523,659,784,1047])]))
print('ui ok')
