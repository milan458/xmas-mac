# Painted fox puppet: source

`../fox-painted.html` is a single self-contained page: open it in a browser. It is built from the owner's
painted parts sheet (made with Gemini, Dec 2026), cut into pieces and rigged.

Inputs, cut from the sheet with the white background removed:
- `p_full.png`: the whole fox in side view, 659 × 411, ground at y 403. The legs and body come from this.
- `p_head_open.png`, `p_head_closed.png`: the heads, eyes open and asleep.
- `p_tail.png`: the tail.

Build, from this folder:

```bash
python3 build_parts.py && python3 finish_parts.py && python3 make_html.py && mv fox-painted.html ..
```

- `build_parts.py` cuts the legs (upper, shin, paw), body, heads and tail into `part_*.png` and writes `rig.json`
  with the joints.
- `finish_parts.py` fades the heads into the neck and unbends the tail into a straight strip. Run it after every
  `build_parts.py`.
- `make_html.py` embeds the parts and rig into `template.html`.

Needs Python 3 with Pillow, numpy and scipy.

The rig: two-bone legs solved with IK and a paw that stays flat while it carries weight; the gait advances with
the distance walked, so a planted paw never slides; a tail of eight spring-jointed slices; the head turns about
the neck and swaps to the closed-eyes picture to blink and sleep. Sitting and lying are poses of the same pieces.
