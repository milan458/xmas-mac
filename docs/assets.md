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

## Second batch (13 Dec 2026)

Owner approved "generate all images" at about 1,400 credits. Seedream 5.5, one variation each, 2K 16:9. Spent
932 credits: 11 x 82 for pictures plus 2 x 15 for background removal (hat and scarf came back on white; the
rest came back transparent). Unused alternatives can still be made from the same flow.

Processing for all: alpha below 12 cleared (faint haze), cropped to alpha above 40, small margin, scaled.

| File | Prompt (after the shared prefix unless noted) | Size |
|---|---|---|
| `plough.png` | "A small red snowcat (tracked snow groomer) seen exactly from the side, facing right: a compact enclosed cab with warm lit windows and a little amber roof light, wide black rubber tracks with grey road wheels, a wide yellow plough blade lowered at the front, a light layer of fresh snow on the roof and the top of the blade. Charming compact proportions, realistic painted metal and rubber." | 480x259 |
| `hat.png` | "A single hand-knitted winter beanie hat for a snowman, front view, slightly tilted: deep teal wool with a folded cuff, a thin red stripe in the cuff, and a big fluffy cream pom-pom on top. Visible knit texture, a light dusting of snow on top. Empty hat, nobody wearing it, flat bottom edge." | 256x306 |
| `scarf.png` | "A red hand-knitted wool scarf as it sits wrapped around a snowman's neck, front view: a horizontal band wrapped once, knotted at the front left, with one fringed tail hanging straight down, ribbed knit texture with two thin white stripes near the ends. Only the scarf, no neck or body, nothing else." | 320x176 |
| `sleigh.png` | own prefix: "photorealistic storybook render, soft moonlight from the upper left, isolated on a fully transparent background, no ground, no shadow, no text, wide composition with the whole team in frame." + "Santa Claus in a red wooden sleigh with gold trim and curled runners, a sack of wrapped presents behind him, pulled by four reindeer harnessed in pairs with red reins and small gold bells, flying through the air at full gallop, exact side view travelling to the right, a faint trail of sparkles behind the sleigh." | 960x403 |
| `bulb.png` | "A single C7 Christmas light bulb hanging straight down: clear, slightly frosted colourless glass, unlit, with a short dark green plastic socket at the top. Close-up, the bulb fills the frame vertically." Tinted per bulb in the app. | 62x128 |
| `folder_*.png` (6) | own prefix: "A macOS-style desktop folder icon, front view, the classic tabbed file-folder shape with rounded corners filling a square frame, (glossy) high-detail 3D render, soft studio light from above, isolated on a fully transparent background, no text." + style: snowy (red, snow, icicles, holly), gift (green paper, gold stars, red ribbon and bow), ginger (gingerbread, piped icing, gumdrops), ice (translucent ice, fern frost), sweater (red knit, cream reindeer pattern, ribbed cuff), cabin (log planks, snow, fairy lights, glowing window). | 512x512, centred at 90% |

## Still drawn in code

| Piece | Where in code | Suggested prompt (after the shared prefix) |
|---|---|---|
| Carrot nose | `ProceduralArt.carrot` | "a single small carrot, side view pointing right, no leaves" |
| Snowman coal and stick arms | drawn as discs and lines in `ToySprites` | "a lump of coal" and "a thin bare twig with a fork" |
| Frost | procedural in `SpriteShaderSource` (mode 6) | a 5K tileable frost texture with fern crystals on black, if the procedural one is not real enough |

`ProceduralArt.bulb` and `ProceduralArt.plough` stay as fallbacks if a picture is missing.
