# Color Call
**Pitch:** A colour word appears in the centre printed in a different ink; everyone races to tap the right colour on their own button row.

## Rules
- Centre panel shows a word (RED, BLUE, GREEN, YELLOW; PURPLE/ORANGE on harder levels) in a mismatched ink. Default rule: TAP THE INK.
- Each player has their own buttons; first correct tap +1, wrong tap -1 (min 0) and lock-out for that word. New word 0.4 s after a point; 3 s timeout.
- Win: FIRST TO 10 (or BEST OF 3). Round cap 45 s, highest score wins.
- Word is printed twice (upright and rotated 180) so both sides read it; rule line under it.

## Player counts
- 1P: 45 s solo, streak bonus every 5 correct, beat best score; word timeout shrinks.
- 2P: each zone has a row of 4 buttons (button order shuffled per player so you cannot copy).
- 3P/4P: quadrants, buttons as a 2x2 grid (a row of 4 is only ~40 px wide in a quadrant). P3/P4 rotated 180.

## Difficulty
- KID: 4 colours, always TAP THE INK. NORMAL: 4 colours, rule flips rarely. PRO: 6 colours, "FLIP! TAP THE WORD" rule flips every ~4 words with a 0.8 s warning flash, shorter timeout.
- Word is never the same as its ink.

## Wi-Fi
- Host picks word, ink, rule and per-player button order; sends to all. Phone shows panel plus own buttons.
- Tap sent with timestamp; host takes earliest correct tap, broadcasts score. Wrong taps only lock that player.

## Juice
- Pop sound per tap, rising ding on +1, buzz on -1; haptic tick on tap, success tap / error pattern.
- Correct button gets a white halo and check, "+1" pill pops in zone; rule flip slams in gold with a screen shake.

## Reuse
- Seat emblems, score pills, zone colours, intro/PLAY chrome, round pause button. No critter art needed.

## Open questions
- Buttons: add a shape glyph on each colour for colour-blind players?
- Locale: colour words need translating, and the ink must match the localised word, not the English one.
