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

## Third batch (13 Dec 2026)

Owner approved about 679 credits for 7 sheets. Seedream 5.5, one variation each, 2K 16:9 (2720x1536). All 7 came
back already transparent, so no background removal was needed: **574 credits** (7 x 82).

Each sheet asks for several separate objects "in a clean grid ... with wide empty space between them, none
touching". Processing (done once, by hand): alpha below 12 cleared, objects found as connected
areas of alpha above 40 (dilated 18 px so a mitten string stays with its mitten), sorted by row then column,
cropped with a 6 px margin and scaled to the size below.

| Files | Sheet prompt (abridged; prefix "Photorealistic product render, soft light from the upper left, isolated on a fully transparent background, no ground, no shadow, no text.") | Size (largest side) |
|---|---|---|
| `stocking_{red,green,stripe}.png` | three Christmas stockings hanging straight down: red felt with white cuff, green cable knit with cream cuff, candy-stripe knit; loop top left, toe right, snow on cuffs | 220 |
| `advent_{robin,owl,fox,penguin,polarbear,rabbit}.png` | six small winter animals, sitting (storybook render prefix) | 256 |
| `advent_{gingerbreadman,candycane,cocoa,gingerbreadhouse,pudding,cookies}.png` | six Christmas treats | 256 |
| `advent_{nutcracker,train,snowglobe,teddy,rockinghorse,bauble}.png` | six classic toys | 256 |
| `advent_{mittens,lantern,wreath,skates,presents,reindeer}.png` | six cosy winter objects | 256 |
| `leaf_1..8.png` | eight autumn leaves lying flat, from above (maple red and orange, oak, birch, ginkgo, cherry, beech, sycamore) | 128 |
| `petal_1..4.png`, `blossom_1..3.png`, `springleaf.png` | four cherry petals; two cherry blossoms, one apple blossom, one spring leaf | 96 / 128 |

The day each advent picture appears is in `CozyKit/Extras.swift` (`Advent.items`).

### Fourth batch: season pictures (343 credits)

Four sheets the same way (Seedream, 2K 16:9, 82 credits each); the summer sheet came back with a background
and went through birefnet background removal (15 credits). Split with the same script.

| Files | Sheet prompt (abridged) | Size |
|---|---|---|
| `season_{bluebird,tulips,ladybird,bunny,daisies,nest}.png` | six spring things: bluebird on a budding twig, tulips in a pot, ladybird on a leaf, sitting bunny, daisies, nest with blue eggs | 256 |
| `season_{sunflower,lemonade,watermelon,beachball,sunhat,icecream}.png` | six summer things | 256 |
| `season_{pumpkin,acorns,mushrooms,hedgehog,squirrel,leafpile}.png` | six autumn things | 256 |
| `butterfly_1..6.png` | six butterflies from above, wings open: monarch, morpho, swallowtail, cabbage white, red admiral, peacock | 160 |

Where they go is in `ExtrasSystem.seasonDecor`.

### Fifth batch: screen saver scenes (984 credits)

Twelve full scenes (Seedream, 2K 16:9, 82 credits each), saved as JPEG (quality 86) in `Assets/SaverScenes`
as `<season>_<name>.jpg`. `scripts/bundle.sh` copies them into SkyDrift.saver; the saver picks the ones whose
name starts with the season. Shared prefix: "Cinematic painterly matte painting, cosy storybook realism, wide
16:9 landscape, no people, no text" (winter adds "no falling snow", since the snow is live).

| File | Scene |
|---|---|
| `winter_village` | snowy village at night, warm windows, church steeple, moon and stars |
| `winter_cabin` | log cabin among snowy pines under green and violet northern lights |
| `winter_lake` | frozen mountain lake under a full moon, one distant cabin light |
| `winter_square` | old-town square with a big lit Christmas tree and street lamps |
| `winter_valley` | mountain valley at dusk, alpenglow, frozen river, small farmhouse |
| `winter_lanterns` | forest path at night lit by hanging lanterns |
| `spring_cottage` | stone cottage by a cherry orchard, tulips and daisies, twilight |
| `spring_lake` | misty lake at dawn framed by cherry blossom, wooden jetty |
| `summer_meadow` | meadow by a lake at late dusk, oak tree, crescent moon |
| `summer_beach` | sandy beach at sunset with dunes and beach huts |
| `autumn_lane` | country lane under red and gold trees at golden hour |
| `autumn_farm` | farmhouse with pumpkins under a harvest moon |

Upscaled 14 Dec 2026 (owner chose 2x after a 2x/3x side by side): Topaz Image Upscale, High Fidelity V3, 2x,
from 2720x1536 to 5440x3072, saved as JPEG quality 88 (about 2.5 MB each, 30.5 MB for the twelve). 485 credits
a scene; with the 3x sample, 6,790 credits in all. Sharp on every Mac display up to 5K; Pro Display XDR (6K)
scales them up slightly.

### Sixth batch: winter toys (736 credits, over the 470 approved)

Five sheets (Seedream, 2K 16:9), 14 Dec 2026, for the toys in `PlaySystem`. The owner approved up to 470
credits; four of the sheets were charged 163.6 credits each instead of the expected 82 (the fox sheet was
81.8), so the batch cost about 736. The icicle sheet came back on white; its background was removed
locally (flood fill from the edges on near-white, soft 2.5 pt edge), not with paid background removal.
Split with the same script; scarf colours are hue shifts of `scarf.png`, made offline.

| Files | Sheet prompt (abridged) | Size |
|---|---|---|
| `fox_{sneak,run,hit,smug}.png` | one red fox, four poses: sneaking low, running with a red knitted scarf in its mouth, knocked on its back by a snowball, sitting smug | 256 |
| `skater_{child,woman,man,penguin}.png` | ice skaters side on, gliding right: child in a red puffer, woman in a green coat and earmuffs, man in a navy coat and striped scarf, a penguin sliding on its belly | 256 |
| `icicles_{1,2,3}.png`, `broom.png` | three clusters of icicles hanging from a snow cap (wide, long, narrow); a twig broom | 256 |
| `gingerbread_{run,leap}.png`, `snowblower.png` | a gingerbread man running and leaping; a red snowblower throwing snow | 256 |
| `ice_rink.png` | seamless scratched ice, cropped square | 512 |
| `scarf_{green,blue,gold,purple}.png` | made from `scarf.png` by hue shift | 320 |

### Seventh batch: Santa on a rope (164 credits, owner: "dont worry about the cost", 14 Dec 2026)

One sheet (Seedream 5.5, 2K 16:9), four poses of the same Santa holding a rope that runs to the top edge, split
at 420 px high. `PlaySystem` places each picture by where its rope meets the top edge (measured at row 2, as a
fraction of the width: down 0.275, wave 0.759, give 0.336, up 0.345) so the rope stays put between poses.

| Files | Sheet prompt (abridged) | Size |
|---|---|---|
| `santa_rope_{down,wave,give,up}.png` | Santa on a rope: climbing down hand over hand, hanging by one hand and waving, holding out a wrapped present, climbing up | 420 high |

### Eighth batch: autumn leaf blower (164 credits, owner approved up to 170, 14 Dec 2026)

One sheet (Seedream 5.5, 2K 16:9), came back transparent. Split on empty columns and scaled to 300 px high.
In autumn the Plough button sends this gardener instead of the snowcat (`ToySystem.PloughRun.leafBlower`); the
nozzle is at (0.99, 0.325) of the picture, where `FlutterFall.blow` lifts the fallen leaves.

| Files | Sheet prompt (abridged) | Size |
|---|---|---|
| `leafblower_{walk1,walk2,blow}.png` | a gardener in a mustard quilted jacket, rust beanie, cords and green wellies with an orange backpack leaf blower, side on facing right: two walking steps and one braced, blowing | 300 high |

## Music (no files, no credits)

`CozyKit/Jingles.swift` holds four carols in the public domain (Jingle Bells, 1857; Deck the Halls, Welsh, 1500s;
We Wish You a Merry Christmas, English, 1500s; Silent Night, 1818), written out note by note with our own
chords. `CozyKit/MusicBox.swift` plays them on a music box synthesised in code, and the app adds Apple's
built-in hall reverb. No recording, sample or generated audio is used, so there is nothing to license.

## The fox companion's coats (owner's sheets, Dec 2026)

`fox_atlas.png` is the cartoon fox's rig atlas, built by `docs/prototypes/fox-cartoon-src` from the owner's
Gemini sheets. `fox_atlas_{gold,scarlet,sky,leaf,plum,coral,teal,frost}.png` are the same atlas recoloured
from the owner's eight coloured sheets (`docs/prototypes/fox-cartoon-src/skins`, `recolour.py`), and
`fox_skin_*.png` are the eight foxes cut from the owner's line-up, for the Fox page. Nothing generated here.

## Still drawn in code

| Piece | Where in code | Suggested prompt (after the shared prefix) |
|---|---|---|
| Carrot nose | `ProceduralArt.carrot` | "a single small carrot, side view pointing right, no leaves" |
| Snowman coal and stick arms | drawn as discs and lines in `ToySprites` | "a lump of coal" and "a thin bare twig with a fork" |
| Frost | procedural in `SpriteShaderSource` (mode 6) | a 5K tileable frost texture with fern crystals on black, if the procedural one is not real enough |

`ProceduralArt.bulb` and `ProceduralArt.plough` stay as fallbacks if a picture is missing.

## Planned: ninth batch, the tree raid (not made yet, waiting on the owner)

For the owner's request of 18 Dec 2026: a better tree to decorate, ornaments that can go on the tree or anywhere
on the screen, a yeti who breaks snowmen and chops the tree, and a tree thief whom two snowmen drive off. The
thief cannot be the Grinch (Dr. Seuss's character): it is an original character instead (the raccoon bandit
below, unless the owner picks another). Four sheets, Seedream 5.5, 2K 16:9, about 164 credits each (656 in all,
plus 15 for each background removal), or the owner runs the same prompts in Gemini, as for the fox.

Every sheet: "one sheet, the same character drawn identically in every pose, side on facing right, evenly
spaced with clear empty space between poses, plain white background, soft light from the upper left, no
ground, no shadows, no text, no labels."

| Sheet | Files | Prompt |
|---|---|---|
| Tree in parts | `tree2_{tier1,tier2,tier3,trunk,stand}.png`, `tree2_felled.png`, `tree2_stump.png` | a small full Nordmann fir with NO decorations and NO lights, drawn as separate pieces side by side: the top tier with its tip, the middle tier, the bottom tier, the bare trunk, a dark wooden cross stand; then the same whole tree lying on its side, felled, and the cut stump left on the stand with a pale fresh cut and a few chips. Fresh snow on the upper surfaces of the branches |
| Ornaments | `orn_{bauble_red,bauble_gold,bauble_blue,star,bell,candycane,pinecone,gingerbread,bird,icicle,snowflake,heart}.png` | twelve separate Christmas tree ornaments, each hanging from a short loop of thread: red glass bauble, gold glass bauble, blue glass bauble with a white stripe, five-point brass star (for the top), small brass bell, striped candy cane, pine cone with a red ribbon, iced gingerbread star, felt robin, clear glass icicle, white wooden snowflake, red felt heart |
| Yeti | `yeti_{walk1,walk2,windup,throw,axe_up,axe_down}.png` | an original friendly-grumpy yeti, stocky and shaggy, frost-white fur with pale blue tips, slate-grey face and hands, two small tusks, bushy brows, carrying a long-handled woodcutter's axe with a red head: two walking steps, winding up to throw a snowball (snowball in his raised hand), the throw, the axe raised over his shoulder, the axe swung down level |
| Tree thief | `thief_{tiptoe1,tiptoe2,grab,carry,hit,flee}.png` | an original raccoon bandit, plump, grey with a black eye mask and a ringed tail, a too-small green woolly hat and an empty burlap sack: two tiptoe steps sneaking, reaching up and grabbing a tree trunk with both paws, hurrying off with a small fir tree over his shoulder, flinching with a snowball bursting on his head, running away with no tree, sack flapping |

In the app: the tree's tiers sway a little each (wind and the window's motion), the ornaments hang from the
tree's branches or from any edge (window tops, the Dock, the menu bar) and swing; the felled tree and stump
come in when the yeti's third swing lands. The yeti's poof as he vanishes and the snowballs are drawn in code.

### Direction sheets for the yeti and the thief (982 credits, owner: "its alright to use credits", 18 Dec 2026)

Six Seedream 5.5 sheets (2K 16:9, 164 credits each), one design each, four poses. Previews in
`docs/prototypes/raid-directions` (the full 2720x1536 sheets are in ElevenLabs flow FqT0sFB6V1xVesLQPhic).
Yeti A: grumpy, frost-white, red axe, fox-style cartoon. Yeti B: lanky, horned, grey-blue, 3D storybook.
Yeti C: small, round, cheeky, cream with a blue scarf, cartoon. Thief A: raccoon bandit, cartoon. Thief B:
bramble goblin in a hooded cloak, 3D storybook. Thief C: magpie burglar in a striped jumper, cartoon.
The owner picks one of each; the full pose sheets for the app come from the pick.
