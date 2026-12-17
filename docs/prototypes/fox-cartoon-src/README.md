# Cartoon fox puppet: source

`../fox-cartoon.html` is one self-contained page. It is built from two sheets the owner made with Gemini
(Dec 2026): `parts_sheet.png` (three heads, ears, body, tail, four whole legs and the assembled fox) and
`poses_sheet.png` (standing, walking, sitting, asleep and laughing).

Build, from this folder (Python 3 with Pillow, numpy, scipy and opencv-python-headless):

```bash
python3 cut.py && python3 layout.py && python3 prep.py && python3 rig.py && python3 make_html.py && mv fox-cartoon.html ..
```

- `cut.py` lifts every piece off the white paper, keeping its ink edge soft, into `src_*.png`.
- `layout.py` holds where each piece sits on the assembled fox (found by template matching) and writes a check image.
- `prep.py` scales the pieces and fades the leg tops and the neck into the body, so the joins don't show.
- `rig.py` writes `rig.json`: leg joints and centre lines, the tail's centre line, and the sitting and sleeping
  pictures (scaled to match, with the sitting fox's own head taken off so the head piece can move).
- `make_html.py` embeds everything into `template.html`.

How it moves: each leg and the tail is drawn as thin slices along its centre line, each slice turned by the angle
at its height, so they bend smoothly. Legs are two-bone IK with the paw kept flat while it carries weight, and the gait
advances with the distance walked. The tail is a chain of six angle springs. The head turns about the neck, blinks,
and laughs when the fox is clicked. Sitting and sleeping are the whole drawn poses, swapped in with a quick squash.
