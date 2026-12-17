# Performance log

Measure on a real Mac after each build-order step. Activity Monitor: CPU tab (% CPU, averaged over a
minute) and Energy tab (Energy Impact, 12 hr Power is not needed). Close other apps; one window open;
default settings unless stated.

Since 1.2, Settings > General shows SkyDrift's own figures live ("CPU 2.1% · 84 MB · 60 fps · 1,240
flakes", CPU averaged over 10 seconds), and Copy Diagnostics includes the same line. Wait 20 seconds
after changing a setting, then copy that line into the Notes column alongside Activity Monitor's figure.

| Date | Build (commit) | Mac, macOS | Displays | Power | Setting | % CPU | Energy Impact | Memory | Notes |
|---|---|---|---|---|---|---|---|---|---|
| | | | | Plugged in | Snowfall 60% | | | | |
| | | | | Battery | Snowfall 60% | | | | |
| | | | | Battery, Low Power Mode | Snowfall 60% | | | | |
| | | | | Plugged in | Blizzard (100%) | | | | |
| | | | | Plugged in | Snow off | | | | Should be ~0% |

Reference points from rivals (self-reported, docs/research): Snowbank about 0.5% CPU and 70 MB;
snowmac 5 to 8% CPU at 60 fps; SnowHush about 6% of one core.
