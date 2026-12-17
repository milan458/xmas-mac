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

One switch, "Fox companion", in the panel and Settings, off by default for people who already have
the app and on for new downloads (owner to choose). A "How lively" choice: Sleepy, Normal, Playful.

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
