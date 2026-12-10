# Echo
**Pitch:** Your four tiles play a growing tune; everyone repeats it on their own zone, one slip and you are out.

## Rules
- Each zone has 4 tiles (diamond, hexagon, flower, ring), each with its own pentatonic tone and bright colour (gold, pink, teal, purple). Original shapes and sounds, no branded look.
- Round: all zones show the SAME sequence (WATCH), then everyone taps it back at once (YOUR TURN). Sequence grows by one each round.
- Wrong tile or 3 s with no tap = knocked out (OUT sticker, zone dims). Last one standing takes the point.
- Match: FIRST TO 3 round wins (chip: LAST STANDING / BEST OF 3). A round lasts ~30-60 s; sequence length is capped at 12 (all survivors at the cap share a sudden-death speed-up).
## Player counts
- 1P: solo streak, beat your best length (no OUT race); 3 lives, a miss costs a life and replays the round.
- 2P: head to head, first slip loses the round. 3P/4P: survivors continue; knocked-out players watch with their tiles still playable as a quiet "practice" tone.
## Difficulty
- KID: 3 tiles, slow playback, no timeout, one free retry. NORMAL: 4 tiles, medium tempo. PRO: faster playback, 2 s timeout, last-step tiles flicker.
## Wi-Fi
- Host picks the seed and sends the sequence; each phone plays it locally, sends tap events (tile, timestamp) and an OUT event. Host arbitrates ties (same-length finishers).
## Juice
- Lit tile pops 1.07x with white glow; tone per tile; rising pitch on streak; soft thud + red OUT sticker with a haptic buzz on a miss; confetti for the survivor; light haptic tick per correct tap.
## Reuse
- Zone/HUD/pill/pause components, score pills, seat emblems, intro card, audio synth (tones can be generated, no new assets).
## Open questions
- Should knocked-out players stay out for the whole round (current) or lose a life instead (gentler for families)?
- Same sequence for all (current, fair) vs a different random one per player?
