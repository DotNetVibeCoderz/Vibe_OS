#!/usr/bin/env python3
"""Write assets/video/kebun.web (VP8 + Opus in WebM), assets/video/senja.mp4
(Motion JPEG + MP3 in MP4) and assets/video/embun.web (VP9 + Opus in WebM,
with hidden ALTREF frames), tunas.web (VP9 profile 3) and tetes.web (VP9 with
inter-frame segmentation): original 5-second clips made from ffmpeg's
generated sources (a Mandelbrot zoom, moving gradients) and a synthesized
chord. ffmpeg comes from $FFMPEG, else imageio-ffmpeg's binary, else PATH (it
needs libvpx, libopus and libmp3lame). bzimage copies them onto /disk, where
the Video app opens them through Buitenzorg.Media.Movie. Names on the command
line write only those clips (`make-video-clips.py embun.web`).
"""
import os, shutil, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'assets', 'video')


def ffmpeg():
    if os.environ.get('FFMPEG'):
        return os.environ['FFMPEG']
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError:
        return shutil.which('ffmpeg') or 'ffmpeg'


CHORD = ('aevalsrc=0.25*sin(2*PI*220*t)*(0.6+0.4*sin(2*PI*0.5*t))+0.15*sin(2*PI*330*t)'
         '+0.1*sin(2*PI*440*t+sin(2*PI*3*t)):s=48000:c=stereo')

CLIPS = [
    ('kebun.web', ['-f', 'lavfi', '-i', 'mandelbrot=s=320x180:rate=15:inner=convergence:outer=normalized_iteration_count',
                   '-f', 'lavfi', '-i', CHORD, '-t', '5', '-c:v', 'libvpx', '-b:v', '220k', '-auto-alt-ref', '0',
                   '-c:a', 'libopus', '-b:a', '32k', '-metadata', 'title=Kebun Fraktal', '-shortest', '-f', 'webm']),
    ('senja.mp4', ['-f', 'lavfi', '-i', 'gradients=s=320x180:speed=0.03:c0=0x1F4D2E:c1=0xF2B544:c2=0x7CC4A4:c3=0xE5735F:nb_colors=4:rate=10',
                   '-f', 'lavfi', '-i', CHORD, '-t', '5', '-c:v', 'mjpeg', '-q:v', '6', '-pix_fmt', 'yuvj420p',
                   '-c:a', 'libmp3lame', '-b:a', '64k', '-ar', '44100', '-metadata', 'title=Senja di Kebun', '-shortest']),
    ('embun.web', ['-f', 'lavfi', '-i', 'cellauto=s=320x180:rate=12:rule=110:scroll=1,format=yuv420p,'
                   'colorchannelmixer=rr=0.12:gg=0.55:bb=0.35,hue=s=1.6,format=yuv420p',
                   '-f', 'lavfi', '-i', CHORD, '-t', '5', '-c:v', 'libvpx-vp9', '-b:v', '250k', '-auto-alt-ref', '1',
                   '-lag-in-frames', '16', '-g', '60', '-c:a', 'libopus', '-b:a', '32k',
                   '-metadata', 'title=Embun Pagi', '-shortest', '-f', 'webm']),
    # VP9 profile 3: 10-bit 4:4:4 (what the decoder's high-bit-depth path is checked on)
    ('tunas.web', ['-f', 'lavfi', '-i', 'sierpinski=s=240x136:rate=12:type=carpet,'
                   'colorchannelmixer=rr=0.30:gg=0.75:bb=0.40,format=yuv444p10le',
                   '-f', 'lavfi', '-i', CHORD, '-t', '4', '-c:v', 'libvpx-vp9', '-b:v', '200k', '-auto-alt-ref', '1',
                   '-lag-in-frames', '16', '-g', '48', '-c:a', 'libopus', '-b:a', '32k',
                   '-metadata', 'title=Tunas 10-bit', '-shortest', '-f', 'webm']),
    # VP9 with segmentation on inter frames (realtime cyclic refresh: segment
    # maps with temporal prediction)
    ('tetes.web', ['-f', 'lavfi', '-i', 'life=s=240x136:rate=12:mold=8:life_color=0x7CC4A4:death_color=0x14301F:mold_color=0x2E6B4A,format=yuv420p',
                   '-f', 'lavfi', '-i', CHORD, '-t', '4', '-c:v', 'libvpx-vp9', '-deadline', 'realtime', '-cpu-used', '6',
                   '-aq-mode', '3', '-b:v', '150k', '-g', '48', '-c:a', 'libopus', '-b:a', '32k',
                   '-metadata', 'title=Tetes Segmen', '-shortest', '-f', 'webm']),
]

os.makedirs(OUT, exist_ok=True)
wanted = sys.argv[1:]
for name, args in CLIPS:
    if wanted and name not in wanted:
        continue
    path = os.path.join(OUT, name)
    subprocess.run([ffmpeg(), '-hide_banner', '-loglevel', 'error', '-y'] + args + [path], check=True)
    print('wrote', path, os.path.getsize(path), 'bytes')
sys.exit(0)
