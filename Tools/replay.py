"""Record real frame output and mux sounds using the UI and action events emitted by the game."""
from pathlib import Path
import array
import subprocess as sp
import wave
import sys
import os

root=Path(__file__).resolve().parents[1]
shift='--shift' in sys.argv
route='--route' in sys.argv
folder=root/'Artifacts'/('route-replay' if route else 'shift-replay' if shift else 'replay')
folder.mkdir(exist_ok=True,parents=True)
sp.run(['dotnet','build','Tools/Desktop','-c','Release'],cwd=root,check=True)
exe=root/'Tools'/'Desktop'/'bin'/'Release'/'net8.0'/('Socium.Yard.exe' if os.name=='nt' else 'Socium.Yard')
audio_only='--audio-only' in sys.argv
if audio_only:
    frames=sp.check_output(['ffprobe','-v','error','-select_streams','v','-show_entries','stream=nb_frames','-of','csv=p=0','capture.mp4'],cwd=folder)
    if int(frames)!=(600 if route else 700 if shift else 440): raise ValueError("Длина записи изменилась")
with (folder/('cues.log' if audio_only else 'capture.log')).open('w') as log:
    sp.run([exe,'--record','--size','1280','720']+(['--route'] if route else ['--shift'] if shift else [])+(['--dry-run'] if audio_only else []),cwd=folder,stdout=log,stderr=sp.STDOUT,check=True)
mix=array.array('h',[0])*((30 if route else 35 if shift else 22)*32000)
for line in (folder/'events.tsv').read_text().splitlines():
    frame,name,gain=line.split()
    with wave.open(str(root/'Assets'/'Socium'/'Art'/'Resources'/(name+'.wav'))) as f:
        assert (f.getframerate(),f.getsampwidth(),f.getnchannels())==(32000,2,1)
        samples=array.array('h',f.readframes(f.getnframes()))
    offset=int(frame)*1600
    for j,value in enumerate(samples):
        if j+offset>=len(mix): break
        mix[offset+j]=min(32767,max(-32768,mix[offset+j]+int(value*float(gain)*1.5)))
with wave.open(str(folder/'foley.wav'),'w') as f:
    f.setparams((1,2,32000,len(mix),'NONE',''))
    f.writeframes(mix.tobytes())
sp.run(['ffmpeg','-y','-v','error','-i','capture.mp4','-i','foley.wav','-c:v','copy','-c:a','aac',
        '-b:a','112k','-movflags','+faststart','../SOCIUM-Route.mp4' if route else '../SOCIUM-Shift.mp4' if shift else '../SOCIUM-Yard.mp4'],cwd=folder,check=True)
