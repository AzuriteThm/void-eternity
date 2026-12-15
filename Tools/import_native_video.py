"""Decode the original muted 10-second VSM movie for chart-clock sampling."""
import hashlib
import json
import shutil
import subprocess
from import_original import ORIGINAL, DEST


def main():
    source=ORIGINAL/'MOVIE/C2B_US_MIDSONG.mp4'
    folder=DEST/'Video/UnravelingFrames';folder.mkdir(parents=True,exist_ok=True)
    digest=hashlib.sha256(source.read_bytes()).hexdigest();manifest=folder/'movie.json'
    if manifest.exists():
        old=json.loads(manifest.read_text())
        if old.get('sourceSha256')==digest and len(list(folder.glob('*.png')))==old['frames']:return
    probe=shutil.which('ffprobe');ffmpeg=shutil.which('ffmpeg')
    if not probe or not ffmpeg:raise RuntimeError('FFmpeg and ffprobe are required to import original movie frames')
    stream=json.loads(subprocess.check_output([probe,'-v','error','-select_streams','v:0','-show_entries','stream=avg_frame_rate,width,height','-of','json',str(source)]))['streams'][0]
    n,d=map(int,stream['avg_frame_rate'].split('/'))
    subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-y','-i',str(source),'-map','0:v:0','-fps_mode','passthrough','-start_number','0',str(folder/'%04d.png')],check=True)
    info=dict(frames=len(list(folder.glob('*.png'))),fps=n/d,width=stream['width'],height=stream['height'],sourceSha256=digest)
    manifest.write_text(json.dumps(info,indent=2)+'\n',encoding='utf-8')
    print('Imported native muted movie:',info['frames'],'frames at',info['fps'],'fps')


if __name__=='__main__':main()
