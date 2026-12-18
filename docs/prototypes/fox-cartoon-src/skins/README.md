# Fox coats

The owner's sheets (Dec 2026): `gold.png` ... `frost.png` are the parts sheet redrawn in eight colours,
pixel-aligned with `../parts_sheet.png`, and `lineup.png` shows the eight foxes with two to nine tails.

- `recolour.py <names>` learns each colour from the three heads (they line up exactly with the original
  sheet), as a mapping from the orange fox's colours to the new ones, and applies it to the app's
  `fox_atlas.png`, writing `fox_atlas_<name>.png`. The tongue keeps its own colours. Sitting and sleeping
  come out recoloured too, so every coat uses the same rig.
- `cmp_<name>.png` (not kept) puts the owner's heads over the recoloured originals, to check.
- The Fox page pictures `fox_skin_<name>.png` are the eight foxes cut out of `lineup.png`.

More tails are drawn by the rig (`FoxRig.tailFan`, `extraTails`), not the atlas.
