# Bundled assets

Every object is a finished picture or clip made outside the app (docs/PLAN.md, section 5). This file records how
each one was made so it can be redone or matched.

All stills share the prompt prefix:

> photorealistic product render, soft light from the upper left, isolated on a fully transparent background,
> centred, no ground, no shadow, no text

Seedream 5.5 returned these on **white**, not transparent, so each pick went through `birefnet-v2-bg-removal`
(15 credits) before cropping.

| File (Sources/CozyApp/Resources/Toys) | Source | Cost (credits) | Processing |
|---|---|---|---|
| `tree.png` (598x720) | Seedream 5.5, 2 variations, picked B. Prompt: prefix + "A small, full Nordmann fir Christmas tree on a simple dark wooden cross stand (no pot), natural dense branches lightly dusted with fresh snow on the upper surfaces, a modest number of red and gold glass baubles, a thin warm-white string of small fairy lights wound through the branches with the bulbs switched OFF, a small brass star on top." | 164 + 15 | background removed, cropped to alpha with 6 px margin, scaled to 720 px tall |
| `tree_bulbs.json` | detected from the full-size tree | 0 | warm bright spots 6 to 400 px, merged within 22 px, kept only where at least 45% of a ring around the spot is green foliage (drops star, bauble highlights, branch tips). 32 bulbs, normalised x and y (y up) in the cropped picture |
| `campfire_logs.png` (640x426) | Seedream 5.5, 2 variations, picked A. Prompt: prefix + "A small campfire with NO flames: four weathered split logs leaning together in a low teepee, bark and wood charred black at the centre where they meet, glowing orange embers and cracks in the charcoal at the base, a tight ring of rounded grey river stones around it lightly dusted with snow." | 164 + 15 | background removed (the snow ground went with it), cropped, scaled to 640 px wide |
| `campfire_flame.mp4` (360x498, 4.54 s, 24 fps) | Seedance 2.5, 720p, 5 s. Prompt: "Locked-off static camera. A small campfire flame dancing on a pure black background, no logs, no ground, no smoke, nothing else in frame. Natural orange and yellow flames with a white-hot core, a few sparks drifting upward. Steady gentle flicker, no camera movement, seamless loop, 4 seconds." | 7,002 | ffmpeg: last 0.5 s crossfaded into the first 0.5 s and the first 0.5 s dropped (seam change equals a normal frame step), cropped to x 400 to 920, blacks crushed so the background is 0, scaled to 360 wide, audio dropped, H.264. Drawn with a luma key (alpha = brightest channel), so no alpha channel is needed |
| `gift.png` (264x256) | handoff test set (v1) | earlier | cropped and scaled |

Spent on 13 Dec 2026: 7,360 credits (owner approved option B, up to about 14,657).

The ElevenLabs flows (tree, campfire, flame) hold the unused variations if a different pick is wanted.

## Still drawn in code (asset requests)

These work now but are placeholders. Each needs a finished picture; price each before generating.

| Piece | Where in code | Suggested prompt (after the shared prefix) |
|---|---|---|
| String-light bulb, unlit, neutral glass (tinted in app) | `ProceduralArt.bulb` | "a single small C7 Christmas light bulb, clear frosted glass, unlit, dark green plastic socket at the top, hanging straight down" |
| Plough | `ProceduralArt.plough` | owner to choose: realistic ("a small red compact snow plough tractor with a yellow front blade, side view facing right") or stylised |
| Carrot nose | `ProceduralArt.carrot` | "a single small carrot, side view pointing right, no leaves" |
| Snowman coal and stick arms | drawn as discs and lines in `ToySprites` | "a lump of coal" and "a thin bare twig with a fork" |
| Frost | procedural in `SpriteShaderSource` (mode 6) | a 5K tileable frost texture with fern crystals on black, if the procedural one is not real enough |
