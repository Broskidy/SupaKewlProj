# Checking the scripts without Unity

Claude can't open Unity, so these scripts stand in for it as far as possible. They are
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

* `gd_sim.sh` runs the real Geometry Dash phase (`OffbeatGdMode.cs`) frame by frame
  (`gd_test.cs`) and checks it: the jump's height, length and turn (and that they stay the
  same at other speeds), pads and orbs, how wide the safe "jump now" window is for each
  obstacle, landing on blocks, holes, the cube easing flat after a jump, dust / pad ribbon /
  crash shards, the progress bar, the beat pulse, and that the first pad / orb / portal sparkle
  of the phase cannot throw (the `NullReferenceException` seen in a recording).
  It ends with `FAILURES: 0`.  `./gd_sim.sh bitmap Block 1 2` prints which "jump now" frames get
  through one obstacle (kind, tiles wide, tiles high, picture variant).
* `gd_parity.py` asks both the stage generator (`tools/make_gd_test_stage.py`, which proves a
  stage can be played without a strike using its own copy of the cube's physics) and the real
  game code which "jump now" frames get through each obstacle, and fails if they differ by more
  than one frame.  Run it after changing either: `python3 -I gd_parity.py`.

* `osu_bs_sim.sh` runs the real osu orb (`OffbeatOrbShrink.cs`), osu slider (`OffbeatSlider.cs`)
  and Beat Saber block (`DirectionalBlock.cs`, `OffbeatBlockSplit.cs`) code frame by frame
  (`osu_bs_test.cs`): orbs, sliders and blocks fade in when they appear, orbs and blocks blink
  just before they run out, a sliced block throws sparks along the cut in its own colour, a
  failed block goes grey and fades instead of vanishing, and the grades and strikes (perfect
  ride, missed first circle, leaving the ball, wrong side, nobody cutting it) are still right.
  It also turns blocks to 11 different angles (`blockAngle`) and checks that a clean cut, a wrong
  side, a clipped corner, an off-centre cut, backing out and the any-direction rule behave exactly
  as they do on an upright block.  It ends with `FAILURES: 0`.

* `stage_sim.sh` runs the real stage clock (`OffbeatStagePlayer.PlayStageRoutine`) frame by frame
  against a pretend audio system (`stage_test.cs`) at 30 / 60 / 144 fps, with uneven frame times and
  different audio buffer sizes, and checks what went wrong in a recording: the song is loaded before it
  is scheduled (a song that starts late made every attack early), a song that starts late anyway is
  followed by the clock, the audio delay (picture goes black that long after the song position, the
  arena sound starts that long earlier), the old arena never flashes back after a blackout, the grey DDR
  arrows leave with the old pattern and are there from the first frame of a DDR box, the player starts
  every new box in the middle, grade words from the old pattern don't survive the blackout and never
  stick out of the box (over the score), the audio delay keys work, and the song fades out at the end.
  It ends with `FAILURES: 0`.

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

## The phase 1 stage (Stage 02 - Offbeat Theme)

`tools/make_phase1_stage.py` builds the whole first phase (the first 2:20 of the song) as 20
short patterns, each one real minigame and nothing else (Osu orbs, Osu sliders, Beat Saber blocks,
DDR, Piano Tiles, Geometry Dash - no invented "arrow wall" attacks), each followed by a blackout
and a new box.  Every pattern is built on the song's own beat and proved fair before it is kept
(see the top of that file).  Run it with `--write` to write the stage asset and point the scene at
it, then read the written file back with `python3 -I tools/check_stage_file.py` (field names and
ranges against `OffbeatStage.cs`, no pattern overlapping the next, nothing on screen before its arena
has appeared, one attack kind per pattern, only real DDR lane arrows, no orbs lying on top of each
other, and every hit on the song's 16th-note grid).
