import subprocess, os
RAW='/home/user/audio_work/sfxraw'; OUT='/home/user/audio_work/out'
crowd={'crowd_td_roar','crowd_bed','crowd_ooh','crowd_groan','crowd_defense','crowd_boo','crowd_int','horn'}
loud={'crowd_bed':-23,'crowd_defense':-19,'horn':-16}
def run(a): subprocess.run(a,check=True)
for line in open('/home/user/audio_tools/sfx_map.txt'):
    name,*ids=line.split()
    for i,g in enumerate(ids,1):
        src=f'{RAW}/{g}.mp3'
        isc=name in crowd
        sub='crowd' if isc else 'sfx'
        out=f'{OUT}/{sub}/{name}_{i:02d}.ogg'; print(out,flush=True)
        ch='2' if isc else '1'
        I=loud.get(name,-18 if isc else -14)
        if os.path.exists(out) and os.path.getsize(out)>1000: continue
        if name=='crowd_bed':
            # seamless loop: crossfade last 2s into the start
            tmp='/tmp/bed.wav'
            run(['ffmpeg','-nostdin','-y','-v','error','-i',src,'-ac','2','-ar','44100',tmp])
            run(['ffmpeg','-nostdin','-y','-v','error','-i',tmp,'-i',tmp,'-filter_complex',
                 "[0]atrim=0:21,asetpts=N/SR/TB[a];[1]atrim=21,asetpts=N/SR/TB[b];[b][a]acrossfade=d=2:c1=tri:c2=tri,loudnorm=I=%d:TP=-2"%I,
                 '-ar','44100','-c:a','libvorbis','-q:a','4',out])
        else:
            af=('silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.02,'
                'areverse,silenceremove=start_periods=1:start_threshold=-55dB:start_silence=0.05,afade=t=in:d=0.08,areverse,'
                f'loudnorm=I={I}:TP=-1.5')
            run(['ffmpeg','-nostdin','-y','-v','error','-i',src,'-af',af,'-ac',ch,'-ar','44100','-c:a','libvorbis','-q:a','4',out])
print('ok')
