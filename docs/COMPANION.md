# A year-round companion: design note (change plan 2.12)

17 Dec 2026. A note for the owner to sign off before any art is made or code written. The fox already
in the app (it steals a snowman's scarf) becomes a character who lives on the desktop all year.

## Why

Desktop pets drew 0.4 to 1.8 million views in October and November with no Christmas in them. SkyDrift
is seasonal; a companion gives people a reason to keep it running in March. The fox is already ours:
same art style, already loved in the scarf clip.

## Who he is

A small red fox, the same one, about 90 points tall when sitting. Curious, a little smug, never needy.
He makes no sound unless sound is on, never pops up notifications, and never asks for anything.

## What he does

He lives on the window tops and the bottom of the screen, using the same surfaces the snow uses
(`SettledSnow.landingSurfaces`). He moves only with the window list and the pointer, so he needs no new
permission.

| When | He | Notes |
|---|---|---|
| Most of the time | Walks along a window top or the bottom of the screen, sits, looks around, scratches an ear | Slow, quiet; at most one short move a minute when nothing else happens. |
| You type for a while (idle time stays near zero) | Curls up and naps on a window top, never on the front window, so he never sits over your work | Uses the idle timer the step-away snow already reads. |
| You step away | Wakes, stretches, wanders | Same idle timer. |
| The pointer comes slowly near him | Watches it; a quick flick makes him pounce at it once | Mouse position only, as the pointer play already does. |
| A window he sits on moves slowly | Rides along | Same rule as settled snow. |
| A window he sits on is dragged fast, shaken or closed | Jumps down and lands on whatever is below | Same rules as the snow knocked off. |
| Winter | Steals the scarf (as now), rolls in the drift, leaves footprints in it | The scarf run stays as it is. |
| Spring rain | Sits under a window's edge out of the rain, then shakes the water off | Uses the rain splashes. |
| Autumn | Brings a leaf and drops it on a window top; jumps into the leaf pile | Uses the falling leaves. |
| Summer | Chases a butterfly; naps in the "sun" at the bottom | Uses the butterflies. |
| Click him | Looks at you, then goes back to what he was doing | No menu, no stats. |

## What he never does

- Sit on the front window or cover what you are working on.
- Show up during calls, full-screen video or Focus (the same rules that hide the snow).
- Walk across the screen more than once a minute when you are busy.
- Need Accessibility or Screen Recording.

## Settings

One switch, "Fox companion", in Settings > Toys and on the Toys page. It is on by default (18 Dec 2026,
my choice while the owner had left it open: the owner can flip the default in `AppSettings`). "How
lively" is not built yet; `Companion.liveliness` is there for it.

## What is built (18 Dec 2026, for 1.4)

The look changed from the design above: the owner rejected the painted puppet and asked for a cartoon
character, drew the parts and poses in Gemini (`docs/prototypes/fox-cartoon-src/parts_sheet.png`,
`poses_sheet.png`), and approved the cartoon puppet in `docs/prototypes/fox-cartoon.html`.

- Art: `Resources/Toys/fox_atlas.png` (eleven pieces) and `fox_companion.png` (the Toys tile), made by
  `docs/prototypes/fox-cartoon-src/make_app_assets.py`, which also writes `CozyKit/FoxRigData.swift`.
- `CozyKit/FoxRig.swift`: the puppet from the prototype. Legs and tail bend along their centre lines
  as 2-row slices; legs reach their paws with two-bone IK; sitting and sleeping are whole drawings with
  a squash to swap. One change from the prototype: where slices turn apart (a bent knee) the row at the
  join is stretched behind them to fill the wedge, so no gaps show on the outside of a bend.
- `CozyKit/FoxPuppet.swift`: walk cycle tied to distance (planted paws never slide), tail springs,
  blinking, laughing, the switch between puppet and whole drawings.
- `CozyKit/Companion.swift`: the mind. Walks, sits, stands, leaps between edges, falls (caught by the
  highest edge on the way down), rides windows, leaves the front window after 1.5 s, naps after about
  two minutes of steady typing, wakes after 20 s away, follows the pointer with his head, turns round
  when it stays behind him, pounces on a quick flick in front of him.
- `CozyApp/Toys/CompanionSystem.swift`: window tops from the window snapshot (so he uses them even when
  snow does not pile on windows), the ground and Dock from the snow's edges, clicks from a global
  mouse-down monitor (no permission), about 400 quads a frame from one texture in one draw call.
- He steps out while the scarf fox visits, so there is only ever one fox.
- Tests: `Tests/CozyKitTests/CompanionTests.swift`. Checklist: `docs/TESTING.md`, 12p.

Not built yet: ear twitches and scratching, sounds, "How lively", and making the scarf run one of his
winter moods (it still uses the old fox pictures).

## More alive, and the seasonal moods (18 Dec 2026, after 1.4)

The owner found 1.4's fox "very basic" and pointed at two desktop-pet apps (MicroJoyz, and Pets
Therapy on the App Store). What they show is worth borrowing as feel only, never their art or
wording: you can pick a pet up and throw it, it dangles while held and falls with gravity; you can pet
it; it naps on the Dock now and then; it stays out of the way and costs little CPU. We skip their
speech bubbles, reminders, chat and fly-over events: SkyDrift's fox is a quiet animal, not an
assistant.

Built, all in the same rig and atlas (no new art):

- **Picked up and thrown.** Press on him and drag: he hangs by the scruff, swings like a pendulum
  as you move (nose up at rest, legs hanging plumb, tail swinging), and is thrown with the pointer's
  speed when you let go. He bounces off the outer ends of the screens, lands, and shakes himself off
  after a hard landing. A click without moving is still a laugh (or wakes him). The overlay takes the
  pointer only while it is over him, the way it does for snowballs.
- **Petting.** Stroke the pointer back and forth over him (three turns within a second and a half):
  he stops, closes his eyes, tips his head up and wags. Asleep, he just wags a little.
- **Everyday gestures**: sniffing as he ambles, a play-bow stretch, a yawn, a full shake, looking
  round, turning round twice before lying down (then crouching down into the curl); three paces
  (amble, walk, trot).
- **Routines**: waking is a yawn, a stretch and sometimes a shake. Back after two minutes or more
  away, he greets you: up, a stretch, a trot to where the pointer is, a wag. Thunder makes him jump
  and look about. When the rain stops he shakes himself dry (water drops fly).
- **Naps**: by the campfire (he walks over, circles and lies facing it), sometimes up on the Dock,
  sooner in the summer midday or while it rains.
- **Winter**: paw prints pressed into the drift as he walks; he listens to deep snow, then dives in
  nose first, stays buried head first under a little mound, and pops out shaking off a burst of snow
  (the dive digs a small hole in the drift); he snaps at falling flakes.
- **Spring and autumn**: he chases leaves and petals on their way down and leaps at them (twice at
  most, then gives up and sits); he listens to a pile of fallen leaves and dives into it, scattering
  it; he sniffs out a fallen leaf, picks it up (it leaves the ground), carries it up to a window top
  and lets it flutter down from there.
- **Summer**: he chases butterflies and leaps at them, and sits watching fireflies in the evening.

Where it lives: `Companion.swift` (gestures, plans, the world he sees, being held, events),
`FoxPuppet.swift` and `FoxRig.swift` (stride, bow, shake, wag, open mouth, closed eyes, hanging legs,
where his mouth and paws are), `CompanionSystem.swift` (pointer, world, bits of snow, leaf and water,
the mound, the carried leaf, paw prints, the swing about the scruff), `ExtrasSystem` (what he can
chase, fallen leaves to take, drop and kick), `ToySystem.campfireSpot`. Tests:
`CompanionTests` (23). Checklist: `docs/TESTING.md`, 12q.

Next, if wanted: ear twitches and a scratch, "How lively" (the mind already has `liveliness`),
soft sounds, mousing in the snow at the Dock, a scarf in winter, and the scarf run as one of his moods.
("How lively" is now on the Fox page.)

## Snow play and the Fox page (18 Dec 2026, after 1.4.2)

The owner asked for a separate pet page in the main window, and for the fox to play in the snow:
rolling in it, making a snowball and playing with one the way a cat plays with a ball (the reference
was a YouTube clip, which this environment cannot open; the play follows the usual cat pattern).

- **Playing with a snowball** (`.play`, modes stalk, swipe, chase, trap): he crouches low with his
  tail going, eyes on the ball, then pounces to just behind it, front paws first. One paw comes up
  and bats it (`FoxPose.swipe` lifts the near front leg); the ball rolls off at 180 to 460 pt/s, now
  and then with a little hop, and slows with the snowballs' own friction. He runs after it, aiming
  where it will be, and when it slows within reach he swats it again, traps it under a paw, or drops
  back into a stalk. Now and then he scoops it back under himself and whirls round after it. A bat
  is never strong enough to send it off his edge; near the end of the edge he goes round the ball
  and sends it back the other way. Play lasts 20 to 40 seconds, or until the ball leaves his edge.
  Any loose snowball on his edge can start it (not one being carried or part of a snowman).
- **Making a snowball** (`.push`): on deep enough snow with room ahead, he sniffs, noses a small
  ball into being and pushes it along the edge with his nose, head low, so it collects snow and
  grows, until it is 18 to 28 pt across; then he wags at it, and often plays with it.
- **Rolling in the snow** (`.roll`): crouches down, goes over onto his back (`Companion.belly`,
  0 ... 1), wriggles there for two seconds with his legs paddling in the air, mouth open and eyes
  screwed up, goes back over, gets up, shakes, and the snow where he lay is pressed down. Snow flies
  as he goes over and back and in puffs while he wriggles. He is the puppet all the way through, not
  the sleeping picture spun round.
- **The Fox page** (`PetPage.swift`, in the main window under Toys): his picture, on or off, what
  he is doing now (`Companion.doing`, read once a second into `FoxStatus`), buttons to throw him a
  snowball, roll over, nap or wake, and find him (back to the bottom of the main screen), the "How
  lively" choice (calm 0.6, normal 1, playful 1.5, `AppSettings.foxLiveliness` into
  `Companion.liveliness`), and what he does with the pointer and through the year.

Where it lives: `Companion.swift` (activities, `World.balls`, events `makeBall`, `bat`, `shove`,
`flatten`, `belly`, the page's commands), `SnowballSystem` (`isLoose`, `bat`, `shove`),
`ToySystem` (`looseSnowballs`, `addSnowball(at:radius:)`, `batSnowball`, `shoveSnowball`),
`CompanionSystem` (wiring). Tests: `CompanionTests` (29, with a real
`SnowballSystem` under him). Checklist: `docs/TESTING.md`, 12r.

## Coats and tails (18 Dec 2026, after 1.5.0)

The owner drew eight more coats with Gemini, each as the parts sheet in a new colour, and a line-up of
the eight with two to nine tails (a fox gaining tails as it grows, as in the old stories). The Fox page
now has "His coat": Ember (his own orange, one tail), Gold 2, Scarlet 3, Sky 4, Leaf 5, Plum 6, Coral 7,
Lagoon 8, Frost 9 (`FoxSkin`, `AppSettings.foxSkin`).

- The coloured sheets line up pixel for pixel with the original, so each coat's colours are learnt from
  the heads and applied to the whole atlas, sitting and sleeping pictures included
  (`docs/prototypes/fox-cartoon-src/skins/recolour.py`). One rig fits every coat.
- More tails are drawn, not painted: standing and walking, `FoxRig.tailFan` spreads them from upright to
  low behind him, each bending on the same springs but swaying a little more or less than the next;
  sitting, the extra tails stand in a fan behind his back; asleep, they lie in a fan over it.
- Only the chosen coat's atlas is loaded.

## Turning and rolling in depth (18 Dec 2026, after 1.5.1)

The owner's recordings of 1.5.1: turning round, he squashed flat to a sliver and opened out the other
way, like paper; before a nap he did that four times in a second; rolling, the sleeping picture spun
round like a wheel, standing on its tail at the half-way point. Now:

- **Turning** (`FoxPose.turn`, 0 ... 1, `FoxRig.turnRound`): a turn about a vertical line through his
  middle, taking 0.42 s (`CompanionSystem.turnTime`). Each part's place moves with the cosine of the
  angle, as points on a turning body do, but each part keeps most of its width, because it is round:
  legs and the bushy tail are as wide from the front as from the side, the body and the head keep
  their thickness (floors: legs 0.85, tail 0.72, head 0.62, body 0.5). The head leads, the body and
  legs follow and the tail comes last, so at the half-way point he is seen from the front, head
  already turned, tail still swinging round behind. He dips a little as he turns. When he is thrown
  or held he still turns at once.
- **On his back**: replaced after 1.5.3 by drawn stages, below.
- **Before a nap** he turns round twice (at 0.25 s and 0.9 s) instead of four times, then crouches.
- Each quad says which part it is (`FoxQuad.part`); a negative width means the picture is drawn
  mirrored. Tests: `FoxSkinTests` (turning never goes flat and ends mirrored; on his back his back is
  in the snow and his legs are up), `CompanionTests.testRollsOverInTheSnow`.

## Set down on a window, and the snowman's scarf (18 Dec 2026, after 1.5.2)

- **Set down on a window, he stays.** He leaves the front window after a second and a half so he never
  sits over your work, but a window you put him on yourself is almost always the front one, so he hopped
  straight down (the owner's recording). Now the window you let go of him over is kept
  (`Companion.setDownOn`) until he leaves it on his own.
- **One fox.** While he is about, he is the fox that goes for a snowman's scarf: the old scarf fox no
  longer comes in from the edge of the screen while he fades away. `PlaySystem` asks him
  (`companionHeist`, `Companion.stealScarf(from:)`); he hops down from a window if he is up on one,
  sneaks up low, sits by the snowman grinning, hops up and snaps the scarf, then trots off with it hanging
  from his mouth (`.heist`, `Heist.sneak / gloat / flee`). He keeps it for one or two minutes, sitting
  and wandering with it, then leaves it and it goes back on the snowman. A snowball hits him
  (`Companion.hit(at:)`), picking him up, or rolling, playing or sleeping makes him let go of it at once.
  Events `tookScarf` and `gaveScarfBack`; should he never let go, the scarf comes back after five
  minutes anyway. With him turned off, the old scarf fox comes as before.

## A real roll, from the on-his-back sheet (18 Dec 2026, after 1.5.3)

The owner, on 1.5.2's roll: "This is not rolling", pointing at how a cat rolls over, asks for a belly rub
and plays on its back with all four legs. Turning the side-on puppet about its spine can never show the
belly, so the owner drew a second sheet with Gemini (`fox-cartoon-src/back_sheet.png`, prompt in
`on-his-back-prompt.md`): lying on his side, half over, belly up with his legs in the air, the parts of
the belly-up fox, and the fox seen from the front. `cut_back.py` cuts it, `rig_back.py` scales the pieces
and lays out the belly-up puppet, and `make_app_assets.py` packs them into the atlas (now 1024 x 1024)
and writes `FoxRigData` (`side`, `over`, `front`, `backBody`, `backHead*`, `backLeg*`, `backTail` and
their joints); `skins/recolour.py` makes the eight coats from it as before.

- **The roll** (`FoxPose.belly` 0 ... 2, `FoxRig.roll`): crouched low (the puppet), on his side (1, a
  picture), half over (a picture), then belly up (2), a puppet of its own: the body with his front paws
  folded on his chest, both hind legs up and paddling (`FoxPose.pedal`), the head upside down and
  laughing with his ears on the snow, the tail out behind along the ground. He rocks on the round of
  his back (`tilt`). Each change of drawing (`FoxRig.rollSwaps`: 0.5, 1.25, 1.75) happens inside a quick
  squash and stretch (`rollSquash`), so the eye reads one round body turning over, not a cut.
- **Timeline** (`Companion.rollKeys`): down low by 0.45 s, on his side by 0.9, a moment there, over onto
  his back by 1.6, playing there until 3.4, back onto his side by 3.95, up by 4.4, then a shake. Snow
  bursts as he flops, lands on his back and rolls back; small puffs while he wriggles.
- **Turning**: half-way round (`FoxRig.frontHalf`, 0.13 of the turn either side of the middle) he is the
  front picture, looking at you, instead of a squeezed side view.
- Tests: `FoxSkinTests.testOnHisBackHisBackIsInTheSnowAndHisLegsAreUp`,
  `testRollsOverThroughHisSideAndHalfOverWithASquashAtEachChange`,
  `testTurningRoundEndsMirroredAndNeverGoesFlat`, `CompanionTests.testRollsOverInTheSnow`.
- **On his back with a snowball** (after 1.5.4, `PlayMode.onBack`): playing with a small ball
  (radius 26 or less), when he reaches it or after a paw has held it still, he sometimes (at most once
  in 12 s) flops onto his back beside it, quicker than a roll (`onBackDown`). On the way over he takes
  hold of it (`Event.cradle`, from 0.3 s) and pulls it onto his tummy (`FoxRig.backChest`), where it
  sits behind his folded front paws. For 3 to 5 s he hugs it and bunny-kicks it (`FoxPose.kick`: the
  hind legs come up to it and kick almost together, faster), so it bobs; he rocks and laughs. Then a big
  kick sends it up and away over his head (or he lets it roll off down his tummy), he gets up
  (`onBackUp`) and goes after it. The real snowball is used: `SnowballSystem.cradle` holds it still
  (`Snowball.Support.fox`); one he stops holding falls after three steps, a kick (`bat`) throws it, and
  the pointer can take it from him, when he lets go and gets up. Tests: `SnowballTests`
  (holds then kicks; stops holding and it falls), `CompanionTests.testLiesOnHisBackHuggingTheSnowballAndKicksIt`,
  `FoxSkinTests.testKickingTheHuggedBallHisHindLegsComeUpToIt`. The sheet's own hugging drawing
  (`back_hug`) has a snowball painted in and faces the other way, so it is not used.

## The first plan (before the cartoon art)

## Art needed

The fox has four poses today (`fox_run`, `fox_sneak`, `fox_hit`, `fox_smug`). A companion needs about
ten more, made as one or two sprite sheets in the same style as the existing fox:

walk (2 frames), sit, sit looking back, curled asleep, stretch, pounce, shake (wet), carry a leaf,
roll in snow.

Cost: the third batch of sheets cost about 97 credits a sheet (picture and processing). Two sheets
are about 200 credits. Nothing is generated until the owner approves.

## How it would be built

- `CozyKit/Companion.swift`: the fox's mind as a small state machine (where he is, what he is doing,
  what he wants next), fed the surfaces, the pointer, idle time, season and weather, and tested like
  the other toys. No AppKit.
- `CozyApp/Toys/CompanionSystem.swift`: draws him through the sprite batch like the other toys, and
  makes the existing scarf run one of his winter moods.
- Power: one sprite, stepped only while he moves; when he sleeps, nothing is redrawn but a slow
  breath every second or so.

## Order

1. Owner signs off this note and the art list.
2. Generate the sheets (with approval for the credits), owner picks the look.
3. Build walking, sitting, napping and riding windows first: a clip of him napping on a window and
   jumping off when it closes.
4. Then the seasonal moods.
