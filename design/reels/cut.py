#!/usr/bin/env python3
"""Vertical clips for Reels, TikTok and Shorts (docs/CHANGE_PLAN.md 1.10).

    python3 design/reels/cut.py OUT_DIR [MOMENT ...] [--hook N] [--all-hooks]

For each named moment: cut a stretch from a source recording, make a 1080x1920 H.264 file with the
recording scaled to fill the width over a blurred, zoomed copy of itself, burn one hook line into the
first 2 seconds, and cross-fade the last half second back into the first frames so it loops cleanly.
Silent on purpose: licensed music is added inside Instagram or TikTok.

    python3 design/reels/cut.py out/                      # every moment that has a source, hook 1
    python3 design/reels/cut.py out/ plough --all-hooks   # the plough with each hook line
    python3 design/reels/cut.py --list                    # moments, sources, and what is missing

Output names: <order>-<moment>-h<hook>.mp4, e.g. 01-plough-h2.mp4.

SOURCE QUALITY. The only recordings in the repository are the site's film (1920x1080, with captions
burned in) and the site clips (1280x720). Scaled to 1080 wide they are sharp enough but small; with a
`focus` crop they get bigger and softer. New Retina or 4K recordings of the first three moments
(plough, pointer brush, drag and shake) are asked of the owner (CHANGE_PLAN Part 3, item 7). Put them
in design/reels/src/ with the file names in SOURCES below and the script uses them instead.
Moments with no source yet are listed by --list and skipped.

Hooks never imply an Apple feature (CHANGE_PLAN 1.10, step 4).
"""
import os, subprocess, sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), "..", ".."))
FILM = os.path.join(ROOT, "site", "assets", "media", "film.mp4")
CLIPS = os.path.join(ROOT, "site", "assets", "media", "clips")
SRC = os.path.join(os.path.dirname(__file__), "src")
FONT = "/usr/share/fonts/opentype/inter/Inter-SemiBold.otf"   # any bold sans works; Mona Sans ships as woff2 only

HOOKS = [
    "no one:\nmy Mac on December 1st",
    "the Mac app everyone\nneeds this December",
    "it's snowing\non my MacBook",
    "POV: you shook the window",
]

# Preferred new recording (design/reels/src/<name>.mov) and a fallback from the repository.
# Fallback = (file, start, end, focus) where focus is an optional crop (x, y, w, h) in source pixels
# that is scaled to fill the width, to make a small subject bigger.
MOMENTS = [
    ("plough",       "plough.mov",       (FILM, 45.4, 58.6, (0, 380, 1920, 700))),   # rolls along the Dock, then clears the buried screen
    ("brush",        "brush.mov",        None),                                       # pointer brushing snow off a window: not in any recording yet
    ("drag-shake",   "drag-shake.mov",   None),                                       # window dragged then shaken: not recorded yet
    ("snowman",      "snowman.mov",      (os.path.join(CLIPS, "11-snowman.mp4"), 0.0, 18.0, None)),
    ("santa",        "santa.mov",        (FILM, 15.2, 27.6, None)),                   # climbs down on a rope, presents, lights
    ("snowball",     "snowball.mov",     (FILM, 25.4, 30.4, (0, 300, 1920, 780))),    # the snowmen's snowball fight (short: 5 s)
    ("bury-dig",     "bury-dig.mov",     (FILM, 51.6, 58.6, None)),                   # snow buries the screen, the plough clears it
    ("frost",        "frost.mov",        (FILM, 35.6, 45.4, None)),                   # frost creeps in; SKYDRIFT drawn in it
    ("campfire",     "campfire.mov",     None),                                       # campfire melting the drift: not recorded yet
    ("cpu",          "cpu.mov",          None),                                       # Activity Monitor beside the snow: only after docs/performance.md has a figure
]

W, H = 1080, 1920
HOOK_SECONDS = 2.0
LOOP_FADE = 0.5


def source(moment):
    name, own, fallback = moment
    p = os.path.join(SRC, own)
    if os.path.exists(p):
        d = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p],
                                 capture_output=True, text=True, check=True).stdout)
        return p, 0.0, min(d, 21.0), None, "own recording"
    if fallback:
        f, a, b, focus = fallback
        return f, a, b, focus, os.path.relpath(f, ROOT)
    return None


def esc(text):
    return text.replace("\\", "\\\\").replace(":", "\\:").replace("'", "\u2019").replace("%", "\\%")


def cut(moment, order, hook_i, out_dir):
    src = source(moment)
    if not src:
        print(f"skip {moment[0]}: no recording yet")
        return
    path, a, b, focus, _ = src
    length = b - a
    crop = f"crop={focus[2]}:{focus[3]}:{focus[0]}:{focus[1]}," if focus else ""
    lines = HOOKS[hook_i].split("\n")
    draw = ",".join(
        f"drawtext=fontfile={FONT}:text='{esc(t)}':fontsize=68:fontcolor=white:"
        f"x=(w-text_w)/2:y=330+{i}*88:shadowcolor=black@0.55:shadowx=0:shadowy=3:"
        f"enable='lt(t,{HOOK_SECONDS})'"
        for i, t in enumerate(lines))
    f = ";".join([
        f"[0:v]trim={a}:{b},setpts=PTS-STARTPTS,fps=30,{crop}split=2[s1][s2]",
        f"[s1]scale=-2:{H},crop={W}:{H},gblur=sigma=40,eq=brightness=-0.12[bg]",
        f"[s2]scale={W}:-2[fg]",
        f"[bg][fg]overlay=(W-w)/2:(H-h)/2,format=yuv420p,split=2[m1][m2]",
        f"[m2]trim=0:{LOOP_FADE},setpts=PTS-STARTPTS[head]",
        f"[m1][head]xfade=transition=fade:duration={LOOP_FADE}:offset={length - LOOP_FADE:.3f}[loop]",
        f"[loop]{draw}[v]",
    ])
    out = os.path.join(out_dir, f"{order:02d}-{moment[0]}-h{hook_i + 1}.mp4")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", path, "-filter_complex", f, "-map", "[v]", "-an",
                    "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-profile:v", "high", "-pix_fmt", "yuv420p",
                    "-movflags", "+faststart", "-t", f"{length:.3f}", out], check=True)
    note = "  (under 12 s: record a longer take)" if length < 12 else ""
    print(f"{out}: {length:.1f} s{note}")


def main(argv):
    if "--list" in argv:
        for i, m in enumerate(MOMENTS, 1):
            s = source(m)
            print(f"{i:2d}. {m[0]:<11} " + (f"{s[4]} {s[1]:.1f}-{s[2]:.1f} s" if s else f"MISSING: record design/reels/src/{m[1]}"))
        return
    args = [x for x in argv if not x.startswith("--")]
    if not args:
        sys.exit(__doc__)
    out_dir, names = args[0], args[1:]
    hooks = range(len(HOOKS)) if "--all-hooks" in argv else [0]
    for x in argv:
        if x.startswith("--hook="):
            hooks = [int(x.split("=")[1]) - 1]
    os.makedirs(out_dir, exist_ok=True)
    for i, m in enumerate(MOMENTS, 1):
        if names and m[0] not in names:
            continue
        for h in hooks:
            cut(m, i, h, out_dir)


if __name__ == "__main__":
    main(sys.argv[1:])
