#!/usr/bin/env python3
"""The X launch cut: about 28 seconds from the site's film, opening on Santa.

    python3 design/x/cut.py OUT.mp4 [AUDIO_SOURCE]

Shots are taken from site/assets/media/film.mp4 (1080p, silent) at the times below, joined with short
cross-fades, and faded out at the end. AUDIO_SOURCE is any file with a music track; its first seconds
run under the cut and fade out with the picture. Without it the cut is silent.
"""
import subprocess, sys, os

FILM = os.path.join(os.path.dirname(__file__), "..", "..", "site", "assets", "media", "film.mp4")
# (start, end) in the film, in seconds. Chosen so no shot starts or ends inside one of the film's own fades.
SHOTS = [
    (16.6, 25.6),   # Santa climbs down on a rope, leaves presents, and the lights come on
    (51.9, 58.3),   # the snow buries the screen, the plough clears it
    (61.0, 64.5),   # the fox runs along the Dock, a snowman by it
    (73.5, 75.6),   # autumn leaves
    (79.0, 81.1),   # spring blossom
    (84.5, 86.8),   # summer butterflies
    (95.6, 99.4),   # end card
]
FADE = 0.2          # cross-fade between shots
OUT_FADE = 0.6      # fade to black at the end

out = sys.argv[1]
audio = sys.argv[2] if len(sys.argv) > 2 else None

parts, total = [], 0.0
for i, (a, b) in enumerate(SHOTS):
    parts.append(f"[0:v]trim={a}:{b},setpts=PTS-STARTPTS,fps=30,format=yuv420p[v{i}]")
last = "v0"
total = SHOTS[0][1] - SHOTS[0][0]
for i in range(1, len(SHOTS)):
    length = SHOTS[i][1] - SHOTS[i][0]
    parts.append(f"[{last}][v{i}]xfade=transition=fade:duration={FADE}:offset={total - FADE:.3f}[x{i}]")
    last, total = f"x{i}", total + length - FADE
parts.append(f"[{last}]fade=t=out:st={total - OUT_FADE:.3f}:d={OUT_FADE}[v]")

cmd = ["ffmpeg", "-v", "error", "-y", "-i", FILM]
maps = ["-map", "[v]"]
if audio:
    cmd += ["-i", audio]
    parts.append(f"[1:a]atrim=0:{total:.3f},asetpts=PTS-STARTPTS,afade=t=out:st={total - 1.5:.3f}:d=1.5[a]")
    maps += ["-map", "[a]", "-c:a", "aac", "-b:a", "160k"]
cmd += ["-filter_complex", ";".join(parts)] + maps + [
    "-c:v", "libx264", "-preset", "slow", "-crf", "19", "-pix_fmt", "yuv420p",
    "-movflags", "+faststart", "-t", f"{total:.3f}", out]
subprocess.run(cmd, check=True)
print(f"{out}: {total:.1f} s")
