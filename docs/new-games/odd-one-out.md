# Odd One Out
Pitch: a grid of identical hard-hat moles in every zone, but ONE is different. Tap it first.

## Rules
- Each round every zone shows its own grid (same difficulty, own layout). One mole differs: hat shade, hat tilt, or a missing ear (type picked at random per board).
- First correct tap in a round scores +1 and ends it for everybody; a new board appears after 0.8 s.
- Wrong tap: that zone freezes for 1 s (icy overlay, "FROZEN" pill), no score loss.
- Win: FIRST TO 10 (chip), BEST OF 3 as in other games. Rounds ~30-60 s total; a round has an 8 s timeout (no score, difficulty eases).
- Grids grow 2x2 -> 3x3 -> 3x4 -> 4x4, differences get subtler every 2 rounds (shade delta shrinks, tilt 25 deg -> 8 deg).

## Players
- 1P: solo vs the clock: 10 boards, score = boards solved, each board 6 s; miss = freeze 1 s. Compare with best.
- 2P: bottom P1 upright, top P2 rotated 180 deg. 3P/4P: 2x2 zones, grids use 3 cols x 3 rows so moles stay big enough.
- Difficulty KID / NORMAL / PRO: KID = big grids max 3x3, obvious tilt/ear, 2 s freeze never; PRO = up to 5x5, shade only, freeze 1.5 s.

## Wi-Fi
- Host picks seed + difficulty per round and sends board (grid size, odd index, type); each phone renders only its own board.
- Tap sends (round, index, time); host decides the winner by arrival time and broadcasts score + next round. Freeze is local.

## Juice
- Pop/boing on hit, ring highlight on the odd mole, "+1" gold badge; ice-crack sound + soft haptic on wrong tap, light haptic on hit; tick-up music tempo as score nears target.

## Reuse
- Existing mole + team-colour hard-hat art (hat colour is the tint; ear/hat tilt are small variants), score pills, seat emblems, FIRST TO chip, results screen.

## Open questions
- Missing-ear variant needs an ear-less mole sprite (or mask); OK to add?
- Hat colour per board: fixed gold, or random so it never matches the zone colour?
- Should the first correct tap end the round for everyone (current) or let all find it for points by order?
