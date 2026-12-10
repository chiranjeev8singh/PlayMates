# Tug of War
**Pitch:** A rope runs through the middle with a big knot on it. Mash your pad to pull it toward you. First to drag the knot over their line wins.

## Rules
- The rope runs down the centre seam, goal lines (dashed) sit 1/7 of the screen in from each end. Knot starts at the middle.
- Every tap adds pull; knot position = (pull difference) smoothed, so mashing in rhythm helps and the knot slides back slowly if you stop (spring toward the stronger side).
- Pad has a small fatigue meter: faster than ~9 taps/s gives no extra pull (stops auto-clickers and rewards steady rhythm).
- First knot over your line wins the round. Best of 3 (chip). Timeout at 30 s: knot closer to your side wins.

## Players
- 1P: you at the bottom vs a bot that taps at a steady rate with bursts (difficulty sets rate and burst length).
- 2P: top vs bottom. 3P/4P: 2v2, teammates share a half (P1+P2 bottom, P3+P4 top); their taps add up. 3P = 2 vs 1 with the solo player's pull x1.5.
- KID: bot slow, knot returns slowly, big pad. PRO: faster bot, fatigue cap, quicker spring-back.

## Wi-Fi
- Each phone sends tap counts per 50 ms tick; host sums per side, simulates the knot and broadcasts knot position ~20 Hz. Clients render rope locally with smoothing; host decides the win.

## Juice
- Rope creak that pitches with the knot speed, a thump per tap, bright pad ripple, knot wobble, screen nudge toward the leader, haptic tick each tap (light), heavy pulse when the knot crosses a line, a "SNAP!" burst and slide-off animation on win.

## Reuse
- Mash/tap handling from Tap Race / existing tap game, zone scaffold, bot framework, results screen. New: rope + knot drawing (rounded rect with twist ticks, circle knot).

## Open questions
- Rope direction: vertical through the seam (shown) works for 2P and 4P; ok, or horizontal for 2P?
- 3P: allow 2v1 with a handicap, or hide the game for 3 players?
