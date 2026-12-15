# Checking the scripts without Unity

Claude can't open Unity, so these two scripts stand in for it as far as possible. They are
only for development; Unity ignores this folder (it is outside `Assets`).

* `check.sh` compiles all game scripts with the real C# compiler against small stand-ins for
  Unity's classes (`stubs/`). It finds typos, wrong names and wrong types.
* `sim.sh` runs the real hold-arrow (`RunHoldTail`, `RunAttack`) and long piano tile
  (`RunPianoTile`) code frame by frame at 30 / 60 / 144 fps and with uneven frame times, then
  checks: the held part stays locked to its arrow, moves evenly into the grey arrow, one grade,
  nothing left behind, the yellow on a long tile fades in/out cleanly, and nothing throws.
  It also replays what recordings of the game showed (an arrow touched by the player, the flash
  showing in the very frame the arrow goes, the grey arrow not swelling around a landed arrow).
  It also checks arrows that hit the player (a lane arrow gives one MISS and a burst of sparks; a hold arrow
  gives one MISS, goes grey, stops hurting and gets no grade), and that every Piano sprite has a material of
  its own (without one Unity can draw the yellow of a long tile with the black tile's texture).

* `check_receptor.py` checks that the grey arrow of the DDR row lies exactly under the lane
  arrows (nothing of it may show past the edge of an arrow sitting on it):
  `python3 -I check_receptor.py`

* `check_strips.py` compares the held-arrow strips the game builds with your drawings
  (nothing may appear that isn't in the drawing; top and tail arrows intact):
  `SIMARGS="dumpstrips /tmp/offbeat_check/strips" ./sim.sh && ./check_strips.py /tmp/offbeat_check/strips`

Set up once: `sudo apt-get install -y dotnet-sdk-8.0` (and `pip install pillow numpy`).

What it can't do: show what anything looks like, or run Unity's rendering, physics or audio.
The stand-ins only contain what the scripts use. If a script starts using a new Unity call,
`check.sh` says it is missing, and it has to be added to `stubs/`.
