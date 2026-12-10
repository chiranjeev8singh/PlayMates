# Pipe Twist
**Pitch:** Tap pipe tiles to turn them and join the tap to the bucket before anyone else does.

## Rules
- 4x4 grid of pipe tiles (straight and elbow pieces), tap on top-left, bucket under the bottom-right. One tap on a tile turns it 90 degrees clockwise.
- Everyone gets the SAME layout and scramble; first to connect a full path wins the round point. Water then flows through the path (win juice) while others freeze.
- Match: FIRST TO 5 points. A round is ~15-30 s, with a 45 s cap (no connection = no point, new layout).
## Player counts
- 1P: time attack, solve 5 layouts as fast as you can against your best; stars for time.
- 2P: shared layout, race. 3P/4P: same, grid shrinks to 4x4 at ~44 px in a 195 px zone (still tappable; tiles hit-test a full cell).
## Difficulty
- KID: 3x3 grid, wide pipe, wrong tiles get a gentle wobble hint. NORMAL: 4x4, one decoy branch. PRO: 5x4, more decoys, no hint.
## Wi-Fi
- Host sends layout seed + scramble; each phone solves locally and sends "connected" with elapsed time; host picks the winner (earliest) and broadcasts the flow animation start.
## Juice
- Tap = small ripple, click and pipe clank; cyan water fills pipe by pipe with a rising gurgle and a bubble pop, bucket splashes, CONNECTED! banner and +1 gold pill; haptic burst on the splash; other zones dim.
## Reuse
- Zone/HUD/pill/banner components; sound synth; hard-hat mole could pop out of the bucket as a mascot. New: tap/bucket art, tile rotate animation, path validator (flood fill from tap).
## Open questions
- Do we want tee/cross tiles for PRO, or keep only straight and elbow?
- Should the generated layout guarantee exactly one solution (easier to judge) or allow several?
