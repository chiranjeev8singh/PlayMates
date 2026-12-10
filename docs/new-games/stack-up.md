# Stack Up
**Pitch:** A block slides side to side in your zone; tap to drop it on your tower. Overhang is sliced off. Tallest tower wins.

## Rules
- Each zone has its own tower and a sliding block on a rail at the zone's top. Tap anywhere in your zone to drop it.
- Drop lands on the block below; the overhang is cut off and falls away, so the next block is narrower.
- Perfect drop (within ~4 px of exact): no slice, block grows back +8% (capped at the start width), "PERFECT!" pop, combo ups the grow-back.
- Total miss = block falls, tower is finished (that player is "out" and shows their final height).
- Round: 45 s. Ends at timer 0 or when all but one player have missed. Score = tower height (blocks); tie-break = more perfects, then draw.
- Slide speed rises every 5 blocks; tower scrolls down so the top stays in view.

## Players
- 1P: solo, beat a target height (bronze/silver/gold lines at 10/18/26) or a ghost bot tower; bot places with an error that depends on difficulty.
- 2P: top/bottom zones. 3P/4P: quadrants, same rules, narrower rails (block width scales to zone).
- KID: slow slide, wide start block, perfect window ~10 px, a miss only slices to a minimum width. PRO: fast slide, narrow start, perfect ~3 px, a miss ends the tower.

## Wi-Fi
- Each phone runs its own tower locally with a seeded slide-phase; sync only: drop events (tick + x), block widths/heights, outs, timer start. Others' towers shown as small mini-towers/height chips at the screen edge.

## Juice
- Tap tick, "thunk" on land with pitch rising per perfect, slice "swish", a gold flash and haptic (light impact on land, success notification on perfect, rigid on miss). Slices tumble and fade; tower wobbles slightly past 15 blocks; confetti blocks on win.

## Reuse
- Zone/score pill/timer/pause/results scaffold, the existing round and difficulty framework, haptics + sound manager. New: block slicing (Rect math), sprite-free blocks drawn as rounded rects in zone tone-on-tone.

## Open questions
- Does a miss end the tower (survival feel) or just waste a block? (Preview assumes PRO = ends.)
- Win by tallest at timer, or last player with a block left? Both are supported; confirm which is the headline chip ("TALLEST TOWER" shown).
