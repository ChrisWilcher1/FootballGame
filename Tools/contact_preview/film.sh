#!/bin/bash
# film.sh <seed> <tick> <out.mp4> [before] [after] [cam] : one contact as a video, plus a contact sheet of stills
set -e; cd "$(dirname "$0")"; W=640 H=360
/tmp/contact_preview/bin/contact_preview film $1 $2 /tmp/contact_preview/f$$.rgb ${4:-0.5} ${5:-1.8} $W $H ${6:-0}
ffmpeg -v error -y -f rawvideo -pix_fmt rgb24 -s ${W}x$H -r 60 -i /tmp/contact_preview/f$$.rgb -pix_fmt yuv420p -crf 20 "$3"
ffmpeg -v error -y -f rawvideo -pix_fmt rgb24 -s ${W}x$H -r 60 -i /tmp/contact_preview/f$$.rgb -vf "select='not(mod(n,${STEP:-9}))',scale=420:-1,tile=4x4" -frames:v 1 -q:v 3 "${3%.mp4}.jpg"
rm /tmp/contact_preview/f$$.rgb
