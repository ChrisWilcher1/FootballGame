#!/usr/bin/env python3
"""Regenerate Assets/_Project/Resources/Audio/bank.json from the audio thread's manifest.json.
Usage: python3 Tools/make_bank.py /mnt/project-files/footballgame/audio/manifest.json
Keeps sfx keys that are only in the old bank (e.g. 'kick'); kicks.json / players.json are separate banks."""
import json, os, re, sys
R = 'Assets/_Project/Resources/Audio'
m = json.load(open(sys.argv[1]))
old = json.load(open(os.path.join(R, 'bank.json')))
clip = lambda f: 'Audio/' + os.path.splitext(f)[0]
# Dec 17: touchdown lines that only fit one kind of score get their own event (BroadcastDirector picks it);
# "Pick six!" sat in the plain TOUCHDOWN! pool and was called on a running back's touchdown.
RETAG = {
    'pbp_touchdown_08': 'PICK_SIX',
    'pbp_touchdown_06': 'TD_PASS', 'color_touchdown_02': 'TD_PASS', 'color_touchdown_07': 'TD_PASS',
    'pbp_touchdown_07': 'TD_DIVE',
    'pbp_touchdown_04': 'TD_LONG', 'pbp_touchdown_05': 'TD_LONG', 'pbp_touchdown_11': 'TD_LONG', 'pbp_touchdown_13': 'TD_LONG',
    'color_touchdown_01': 'TD_DRIVE', 'color_touchdown_06': 'TD_DRIVE', 'color_touchdown_08': 'TD_DRIVE',
}
def retag(f, event):
    base = re.sub(r'_t\d+$', '', os.path.splitext(os.path.basename(f))[0])
    return RETAG.get(base, event)
lines = []
for event, voices in m['commentary'].items():
    for voice, takes in voices.items():
        for t in takes:
            lines.append({'voice': voice, 'event': retag(t['file'], event), 'clip': clip(t['file']), 'text': t['text']})
sfx = []
for group in ('sfx', 'crowd'):
    for key, files in m[group].items():
        for f in (files if isinstance(files, list) else [files]):
            sfx.append({'key': key, 'clip': clip(f)})
for key, f in m['ui'].items():
    sfx.append({'key': key, 'clip': clip(f)})
have = {s['key'] for s in sfx}
sfx += [s for s in old['sfx'] if s['key'] not in have]
for e in lines + sfx:
    assert os.path.exists(os.path.join('Assets/_Project/Resources', e['clip'] + '.ogg')), e['clip']
json.dump({'lines': lines, 'sfx': sfx}, open(os.path.join(R, 'bank.json'), 'w'), indent=1, ensure_ascii=False)
print(len(lines), 'lines,', len(sfx), 'sfx')
