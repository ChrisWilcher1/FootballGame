import json, os, glob, re
OUT='/home/user/audio_work/out'
B=json.load(open('/home/user/audio_tools/batches.json'))
lines={l['id']:l for b in B for l in b['lines']}
commentary={}
for f in sorted(glob.glob(f'{OUT}/commentary/*/*.ogg')):
    rel=os.path.relpath(f,OUT); base=os.path.basename(f)[:-4]
    lid,take=base.rsplit('_t',1); l=lines[lid]
    ev=commentary.setdefault(l['event'],{}).setdefault(l['voice'],[])
    ev.append({'file':rel,'line':lid,'take':int(take),'text':re.sub(r'\[.*?\]\s*','',l['text'])})
def files(sub,prefix):
    return [os.path.relpath(f,OUT) for f in sorted(glob.glob(f'{OUT}/{sub}/{prefix}_*.ogg'))]
sfx={k:files('sfx',k) for k in ['hit_tackle','gang_tackle','juke_cut','catch','throw_whoosh','kick','whistle','footsteps','snap_cadence']}
crowd={k:files('crowd',k) for k in ['crowd_bed','crowd_td_roar','crowd_ooh','crowd_groan','crowd_boo','crowd_int','crowd_defense','horn']}
ui={os.path.basename(f)[:-4]:os.path.relpath(f,OUT) for f in sorted(glob.glob(f'{OUT}/ui/*.ogg'))}
E=lambda **k:k
eventMap={
 # keys are MatchRunner event texts (or EvKind names / situational keys the game raises itself)
 'Snap':        E(sfx=[],pbp='SNAP',pbpChance=0.25),
 'PreSnap':     E(sfx=['snap_cadence'],note='play when the offense sets, before the snap'),
 'Throw':       E(sfx=['throw_whoosh']),
 'Catch':       E(sfx=['catch'],pbp='CATCH',pbpChance=0.5,color='CATCH',colorChance=0.2),
 'CatchDeep':   E(sfx=['catch'],crowd=['crowd_ooh'],pbp='CATCH_DEEP',color='CATCH_DEEP',colorChance=0.6,note='raise when a catch gains 20+ yards in the air'),
 'Hit':         E(sfx=['hit_tackle'],pbp='TACKLE',pbpChance=0.25),
 'Whistle':     E(sfx=['whistle']),
 'Kick':        E(sfx=['kick']),
 'BIG HIT!':    E(sfx=['hit_tackle'],crowd=['crowd_ooh'],pbp='BIG HIT!',color='BIG HIT!',colorChance=0.7),
 'GANG TACKLE': E(sfx=['gang_tackle'],pbp='GANG TACKLE',pbpChance=0.6,color='GANG TACKLE',colorChance=0.3),
 'JUKED!':      E(sfx=['juke_cut'],crowd=['crowd_ooh'],pbp='JUKED!',color='JUKED!',colorChance=0.5),
 'SACKED!':     E(sfx=['hit_tackle'],crowd=['crowd_ooh'],pbp='SACKED!',color='SACKED!',colorChance=0.6),
 'SCRAMBLE!':   E(pbp='SCRAMBLE!',color='SCRAMBLE!',colorChance=0.3),
 'INCOMPLETE':  E(sfx=['whistle'],crowd=['crowd_groan'],crowdChance=0.4,pbp='INCOMPLETE',pbpChance=0.7,color='INCOMPLETE',colorChance=0.2),
 'BROKEN UP':   E(sfx=['whistle'],crowd=['crowd_ooh'],pbp='BROKEN UP',color='BROKEN UP',colorChance=0.5),
 'DROPPED!':    E(sfx=['whistle'],crowd=['crowd_groan'],pbp='DROPPED!',color='DROPPED!',colorChance=0.6),
 'THROWN AWAY': E(sfx=['whistle'],pbp='THROWN AWAY'),
 'PICKED OFF!': E(crowd=['crowd_int'],pbp='PICKED OFF!',color='PICKED OFF!',colorChance=0.8),
 'TURNOVER':    E(crowd=['crowd_boo'],pbp='TURNOVER',color='TURNOVER',colorChance=0.6,note='fumbles and other generic turnovers'),
 'TURNOVER ON DOWNS': E(sfx=['whistle'],crowd=['crowd_int'],pbp='TURNOVER ON DOWNS',color='TURNOVER ON DOWNS',colorChance=0.6),
 'TOUCHDOWN!':  E(sfx=['whistle'],crowd=['horn','crowd_td_roar'],pbp='TOUCHDOWN!',color='TOUCHDOWN!',colorChance=0.9,pa='TOUCHDOWN!',paChance=0.5,note='pick-six: also allowed to use pbp line pbp_touchdown_08'),
 'SAFETY!':     E(sfx=['whistle'],crowd=['crowd_ooh'],pbp='SAFETY!',color='SAFETY!',colorChance=0.7),
 'FIRST DOWN':  E(pbp='FIRST DOWN',pbpChance=0.7,color='FIRST DOWN',colorChance=0.25,pa='FIRST DOWN',paChance=0.35),
 'FIRST AND GOAL': E(pbp='FIRST AND GOAL'),
 'HALFTIME':    E(sfx=['whistle'],crowd=['horn'],pbp='HALFTIME',color='HALFTIME',colorChance=1.0,pa='HALFTIME',paChance=0.5),
 'FINAL':       E(sfx=['whistle'],crowd=['horn','crowd_td_roar'],pbp='FINAL',color='FINAL',colorChance=1.0,pa='FINAL',paChance=0.5),
 'GAME_OPEN':   E(pbp='GAME_OPEN',color='GAME_OPEN',colorChance=1.0,pa='PA_WELCOME',paChance=1.0,note='paFirst: PA welcome, then play-by-play, then color'),
 'DOWN_2':      E(pbp='DOWN_2',pbpChance=0.3),
 'DOWN_3':      E(crowd=['crowd_defense'],crowdNote='only when the home team is on defense',pbp='DOWN_3',pbpChance=0.6,color='DOWN_3',colorChance=0.3,pa='DOWN_3',paChance=0.3),
 'DOWN_4':      E(crowd=['crowd_defense'],pbp='DOWN_4',color='DOWN_4',colorChance=0.6),
 'RED_ZONE':    E(pbp='RED_ZONE',pbpChance=0.6),
 'BIG_GAIN':    E(crowd=['crowd_ooh'],pbp='BIG_GAIN',note='raise when the carrier breaks into the open field'),
 'LOSS':        E(pbp='LOSS',pbpChance=0.6),
 'TWO_MINUTE':  E(pbp='TWO_MINUTE',pa='TWO_MINUTE',paChance=0.6),
 'CLOSE_LATE':  E(pbp='CLOSE_LATE',color='CLOSE_LATE',colorChance=0.6,note='one-score game in the last 2 minutes, once per half'),
 'BLOWOUT':     E(color='BLOWOUT',note='lead of 21+, once per game'),
 'PA_DEFENSE':  E(pa='PA_DEFENSE',crowd=['crowd_defense'],note='home team on defense, between plays'),
}
manifest={
 'version':1,
 'unityPath':'Assets/_Project/Audio',
 'format':'Ogg Vorbis, 44.1 kHz. Commentary and sfx are mono; crowd is stereo. Commentary loudness -16 LUFS, sfx -14, crowd -18 to -23.',
 'voices':{'pbp':'Play-by-play (ElevenLabs library voice "Mitchell - Radio Announcer")',
           'color':'Color analyst (ElevenLabs library voice "Smooth Julez")',
           'pa':'Stadium PA (ElevenLabs library voice "Jerry B. - Voice of God Announcer")'},
 'playbackRules':{
   'commentaryQueue':'One commentary clip at a time. Drop a queued clip older than 2.5 s. Never repeat the last 3 lines used for an event.',
   'colorFollowsPbp':'Color line plays 0.4 s after the play-by-play line ends, only if no new play has snapped.',
   'paTiming':'PA plays over the crowd, 0.8 s after the whistle, ducked under commentary by 6 dB.',
   'duck':'Duck crowd bed by 8 dB while commentary speaks.',
   'loops':['crowd/crowd_bed_*','sfx/footsteps_* (while sprinting, pitch 0.95-1.1)'],
   'randomPitch':'sfx: pitch 0.94-1.06 and volume 0.85-1.0 per play to avoid repetition'},
 'eventMap':eventMap,
 'commentary':commentary,'sfx':sfx,'crowd':crowd,'ui':ui}
json.dump(manifest,open(f'{OUT}/manifest.json','w'),indent=1)
n=sum(len(v2) for v in commentary.values() for v2 in v.values())
print('commentary clips',n,'events',len(commentary))
missing=[k for k,v in eventMap.items() for key in ('pbp','color','pa') if v.get(key) and v[key] not in commentary]
missing+= [ (k,key,v[key]) for k,v in eventMap.items() for key in ('pbp','color','pa') if v.get(key) and v[key] in commentary and key not in commentary[v[key]]]
print('missing',missing)
