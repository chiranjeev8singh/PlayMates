# Shadow Match
Pitch: a dark silhouette appears; tap which of 4 coloured shapes makes it. Turned or flipped at harder levels.

## Rules
- Each round every zone shows the same silhouette on its own panel and the same 4 shapes in a shuffled order (shuffle per zone, so you cannot copy a neighbour's tap position).
- First correct tap +1 and the round ends; wrong tap freezes that zone's shapes for 1 s (shapes dim).
- Win: FIRST TO 10; ~30-60 s. 8 s round timeout.
- Shape set (preview): house with chimney, plain house, tree, rocket; later sets add stars, keys, fish, etc.

## Players
- 1P: 10 silhouettes against a 6 s timer each, score = solved; wrong = lose 1 s.
- 2P: bottom P1 upright, top P2 rotated 180 deg (silhouette is rotated with the zone). 3P/4P: 2x2 zones, shapes in a 2x2 block of 72 px tiles.
- KID: unrotated silhouette, 3 options, very different decoys. NORMAL: rotated up to 45 deg. PRO: 4-6 options, rotated + mirrored, near-twin decoys (house vs house with chimney).

## Wi-Fi
- Host sends silhouette id, transform (rotation, mirror) and the option order per phone; phones render locally.
- Tap sends (round, option, time); host picks the winner by arrival time and broadcasts the score.

## Juice
- Silhouette "pops" into colour when solved (fills with the matching shape colour); correct = bright chime + haptic tick, wrong = soft buzz and shapes shake; "+1" gold badge.

## Reuse
- Zone chrome, score pills, results screen; mole/hat art optional as a bonus silhouette ("the mole in the hat"). New shape art is simple vector paths.

## Open questions
- Is mirroring too hard for kids (KID never mirrors)? 
- Share one shape set for all zones, or randomise sets per zone for a fairer feel?
- Do we want a "bonus mole" silhouette every 5th round to use existing art?
