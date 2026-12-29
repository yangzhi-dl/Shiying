from http.server import SimpleHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
import os,json,subprocess,threading,sys,time,functools
base=Path(__file__).resolve().parent
folder=base/'work'
src=folder/'source'
src.mkdir(exist_ok=True,parents=True)
def ffmpeg(args,output):
 if (src/output).exists(): return
 subprocess.run(['ffmpeg.exe','-v','error','-hide_banner','-nostdin','-f','lavfi','-i']+args+['-t','1.4',str(src/output)],check=True)
ffmpeg(['testsrc2=size=1920x1080:rate=12','-c:v','libx264','-preset','ultrafast','-crf','29','-an'],'video.mp4')
ffmpeg(['testsrc2=size=1280x720:rate=12','-c:v','libx264','-preset','ultrafast','-crf','29','-an'],'video720.mp4')
ffmpeg(['sine=frequency=440:duration=1.4','-c:a','aac','-vn'],'audio.m4a')
(src/'en.vtt').write_text('WEBVTT\n\n00:00:00.000 --> 00:00:01.000\nGood morning!\n',encoding='utf-8')
(src/'zh.srt').write_text('1\n00:00:00,000 --> 00:00:01,000\n早上好！\n\n',encoding='utf-8')
ranges=[]
class Local(SimpleHTTPRequestHandler):
 def do_GET(self):
  if self.path!='/slow.mp4':return super().do_GET()
  data=(src/'video.mp4').read_bytes()
  start=int(self.headers.get('Range','bytes=0-').split('=')[1].split('-')[0])
  ranges.append(start)
  self.send_response(206 if start else 200)
  self.send_header('Accept-Ranges','bytes')
  if start:self.send_header('Content-Range',f'bytes {start}-{len(data)-1}/{len(data)}')
  self.send_header('Content-Length',str(len(data)-start))
  self.send_header('Content-Type','video/mp4')
  self.end_headers()
  try:
   for i in range(start,len(data),8192):
    self.wfile.write(data[i:i+8192]);self.wfile.flush();time.sleep(.018)
  except OSError:pass
 def log_message(self,*args):pass
srv=ThreadingHTTPServer(('127.0.0.1',0),functools.partial(Local,directory=str(src)))
threading.Thread(target=srv.serve_forever,daemon=True).start()
url='http://127.0.0.1:%s/' % srv.server_port
def fmt(id,file,**extra):
 return dict(format_id=id,url=url+file,filesize=(src/file).stat().st_size,protocol='http',ext=file.split('.')[-1],**extra)
data={'title':'英语听力：Good Morning! / Lesson 1','id':'TEST-_12345','extractor':'generic','extractor_key':'Generic','webpage_url':url+'video.mp4','duration':1.4,'subtitles':{'en-US':[{'url':url+'en.vtt','ext':'vtt'}]},'automatic_captions':{'en':[{'url':url+'zh.srt','ext':'srt'}],'zh-Hans':[{'url':url+'zh.srt','ext':'srt'}]},'formats':[fmt('140','audio.m4a',acodec='mp4a.40.2',vcodec='none'),fmt('136','video720.mp4',acodec='none',vcodec='avc1',width=1280,height=720),fmt('137','video.mp4',acodec='none',vcodec='avc1',width=1920,height=1080)]}
(work:=folder/'fixture.json').write_text(json.dumps(data,ensure_ascii=False),encoding='utf-8')
out=folder/('英语资料-'+str(time.time_ns())[-8:])
gui='gui' in sys.argv
p=subprocess.run([str(base/('preview.exe' if gui else 'unit.exe')),str(work),str(out)]+([] if gui else sys.argv[1:]),timeout=125)
srv.shutdown()
if p.returncode==0:
 print('Resume offsets',ranges);assert max(ranges)>0
 if len(sys.argv)>1:sys.exit(0)
 assert 'Good morning!' in next(out.glob('*.en.srt')).read_text(encoding='utf-8-sig')
 assert '早上好' in next(out.glob('*.zh.srt')).read_text(encoding='utf-8-sig')
 result=subprocess.check_output(['ffprobe.exe','-v','error','-show_entries','stream=codec_type,width,height','-of','json',str(next(out.glob('*.mp4')))])
 s=json.loads(result)['streams']
 assert any(x.get('height')==1080 for x in s) and any(x.get('codec_type')=='audio' for x in s)
 print('PASS verified subtitle contents, audio and 1080p video with ffprobe',flush=True)
sys.exit(p.returncode)
