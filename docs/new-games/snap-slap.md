# Snap Slap
**Pitch:** Cards flip one by one onto a shared pile; slap your zone the instant the new card matches the one under it.

## Rules
- Deck of 32 cards: 4 critters (hat mole, gold mole, bomb, steel helmet) x 4 colours (pink, purple, teal, orange). Card = white edge, colour panel, big critter, small critter pips in two corners.
- A card flips every 1.2 s (NORMAL) onto the centre pile. MATCH = same critter OR same colour as the card beneath.
- First slap on a match: +1. Slap with no match: -1 (min 0), and that player is locked out for the next flip. Nobody slaps: no change.
- Win: FIRST TO 10 (chips: FIRST TO 10 / BEST OF 3). Round cap 60 s, highest score wins.
- Pile is centred on the seam and the critters are readable from any side (art is near-symmetric, corner pips are mirrored).

## Player counts
- 1P: solo vs the clock, 45 s, +1 per correct slap, -1 per wrong, beat a best score. Optional ghost "bot" on the other side.
- 2P: split screen, P2 rotated 180. Whole own zone is the slap pad (big hand icon).
- 3P/4P: quadrants (P3/P4 rotated 180), smaller pile and hand, same rules. Ties on the same frame go to the earliest touch timestamp.

## Difficulty (KID / PRO slider)
- KID: flip every 1.8 s, match on critter only, 3 colours. NORMAL: 1.2 s, critter or colour. PRO: 0.7 s, decoy near-misses (same hat shade), occasional double-flip.

## Wi-Fi
- Host owns the deck seed and flip clock; broadcasts "card n, time t". Each phone shows the pile plus its own zone only.
- Slap = message with local timestamp; host picks the earliest after latency compensation, broadcasts result and scores.

## Juice
- Card flip whoosh + tick, slap thwack, ding on +1, buzzer on -1. Haptic: light tick per flip, heavy on a slap, error pattern on -1.
- Gold sparkle burst around the pile on a point, "SNAP!" in winner zone, "TOO LATE" in tone for the rest, "-1" pill shakes.

## Reuse
- Mole/gold/bomb/helmet art as card critters; seat emblems, score pills, PLAY/intro chrome from existing intro.

## Open questions
- Should a wrong slap lock the player out for one flip (as above) or only cost the point?
- Do cards need colour-blind shapes? (critter already doubles as the non-colour cue.)
