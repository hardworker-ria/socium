#!/bin/sh
# Use original Sound WAV takes as input. The game ships the cut cues.
set -eu
cd "$(dirname "$0")/.."
dest=Assets/Socium/Art/Resources
cut_cue() {
    ffmpeg -y -v error -ss "$2" -t "$3" -i "$1" -af "volume=$4,afade=t=in:d=0.005,afade=t=out:st=$5:d=0.034" -ar 32000 -ac 1 -c:a pcm_s16le "$dest/$6.wav"
}
cut_cue ArtSource/Foley.wav 0.06 0.24 4 0.2 Click
cut_cue ArtSource/Foley.wav 2.565 0.35 30 0.31 FloorStep
cut_cue ArtSource/Foley.wav 5.94 0.76 7 0.72 Bite
cut_cue ArtSource/Entrance.wav 0.02 0.49 1.65 0.45 PathStep
cut_cue ArtSource/Entrance.wav 2.17 1.26 1.9 1.22 Latch
cut_cue ArtSource/Workshop.wav 0.046 0.988 6 0.952 SawStroke
cut_cue ArtSource/Workshop.wav 1.100 0.930 8 0.894 SawReturn
cut_cue ArtSource/Workshop.wav 4.033 0.410 1.9 0.37 Hammer
# Steady rain, eight seconds. Crossfade the tail back into the first second.
ffmpeg -v error -y -i ArtSource/Shower.wav -i ArtSource/Shower.wav -filter_complex \
"[0:a]atrim=start=1.6:end=9.5,asetpts=PTS-STARTPTS[a];[1:a]atrim=start=0.5:end=1.6,asetpts=PTS-STARTPTS[b];[a][b]acrossfade=d=1:c1=qsin:c2=qsin,highpass=f=65,volume=4,alimiter=limit=0.87:latency=true" \
-ar 32000 -ac 1 -c:a pcm_s16le "$dest/Shower.wav"
ffmpeg -v error -y -i ArtSource/Arrival.wav -af "highpass=f=43,volume=23,acompressor=threshold=0.3:ratio=4:attack=4:release=200,alimiter=limit=0.87:latency=true,atempo=1.23,afade=t=in:d=0.06,afade=t=out:st=4.21:d=0.22" \
-ar 32000 -ac 1 -c:a pcm_s16le "$dest/Arrival.wav"
test "$(wc -c < "$dest/Shower.wav")" -ge 512000
test "$(wc -c < "$dest/Arrival.wav")" -ge 250000
