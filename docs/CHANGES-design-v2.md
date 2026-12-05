# PlayMates design v2: what changed

Branch `design-v2` (commits e3500b8, f8e1c17, 2da8886, 09a4800, 6b1ca3e). Not yet merged to `main`.

## 1. Summary

- The game loop now puts the rematch first. A round ends with a short win moment in the winner's own zone, then a results screen led by a big REMATCH button and an optional best-of-1/3/5 series.
- The seam button now opens a Pause sheet instead of quitting straight away.
- The HUD shows how close each player is to winning, who is leading, and when someone is on match point.
- Whack-a-Mole is fairer to tap and much cheaper to draw. Haptics were retuned, and there is a new switch to turn them off.

## 2. Screen by screen

**Home** (`Screens/HomeScreen.cs`, `HomeScreen`)
- "PLAYERS" is now "WHO'S PLAYING?". The player picker uses pills: a number over that many seat-colour dots. The selected pill is Ink (not green) and slightly larger. Picking one gives a Light haptic.
- The header panel is Ink instead of player-2 blue.
- A third header circle (a phone glyph) turns haptics on and off.
- Each game card has a rule chip in the top-right corner ("FIRST TO 20", "10 SECONDS", "3 ROUNDS", "20 SECONDS"). The game you played last has a gold "LAST PLAYED" tag.

**Intro** (`Screens/GameIntro.cs`, `GameIntro`)
- The colour header is shorter (top 44% instead of 52%), and the icon is a bit smaller.
- A seat strip shows who is playing ("● P1 ● P2") in seat colours.
- There are two chips above PLAY: the win condition (read-only) and the series length. Tap the series chip to cycle ONE ROUND / BEST OF 3 / BEST OF 5 (`CycleBestOf`).
- PLAY gives a Medium haptic. It starts its "press me" pulse after 3 s instead of 0.8 s, and the pulse is gentler.

**Countdown** (`Core/MiniGame.cs`, `MiniGame.Countdown`)
- Each player sees a disc in their tone, with a white ring that drains every beat. "GET READY!" shows under the first number.
- The board shows under a light scrim, so players can see it before play starts. The scrim lifts at GO.
- Light haptic on 3, 2 and 1. Heavy haptic on GO, plus a small star burst.

**In-game HUD** (`Core/MiniGame.cs`, `ZoneHeader`, `HudTrack`, `MiniGame.RefreshHud`)
- A thin progress track sits between the score and timer pills. It fills towards the target, or towards the leader's score when the clock decides. At 80% of the target, the track pulses with a gold tip (match point).
- The leader's score pill wears a small gold crown. The crown only moves once a new lead has held for 1 s, so it never flickers. Tap Race keeps its own crowns, so this one is switched off there.
- Reaction shows round pips instead of the track.
- In Whack-a-Mole the score is the goal, so the timer pill is smaller and carries a clock glyph.
- Every game zone now has faint bubbles in its background.

**Pause** (`Screens/GameHost.cs`, `GameHost.Pause` / `Resume`)
- The seam button is now "II" and no longer an "X". It opens a PAUSED card with RESUME, RESTART and HOME. Time freezes and taps are ignored while the card is open. Opening it gives a Light haptic.

**Win moment** (`GameHost.EndRound`)
- "TIME'S UP!" (or "FINISH!" in Reaction) now shows only when the clock ended the round. Reaching the target skips it.
- The winner's score pill turns white, slides to the middle of their zone and grows. A crown bounces onto it with a star burst, and "YOU WIN!" appears. The other zones dim and say "SO CLOSE!" (runner-up) or "NICE TRY!".
- A circle wipe in the winner's colour (Ink for a tie) grows from their pill into the results.

**Results** (`GameHost.BuildResults`, `GameHost.Celebrate`)
- REMATCH is a full-width green button with a ↻ glyph. It starts breathing after 2 s. Below it are two white circles: HOME and SETUP.
- A series strip shows "SERIES" with each seat's dot and win count. The winner's dot pops with gold sparks.
- In best-of-3 or best-of-5 the screen also shows "BEST OF 3 · FIRST TO 2", "MATCH POINT!" or "P2 WINS THE BEST OF 3!". When the series is won, the banner says "P2 TAKES IT!" and the button becomes NEW SERIES.
- In 2P a small mirrored headline at the top lets the far player read the result. A tie uses an Ink background.
- The "1 win" text that used to sit in the score rows is gone; the series strip shows that now. The buttons give a Medium haptic when they pop in.

**Help** (`GameIntro` help card, `GameInfo.Help` / `HelpFooter` in `Core/GameCatalog.cs`)
- The paragraphs are replaced by three picture rows per game (for example, Whack: your-colour mole +1, gold mole +3, bomb −2), then a one-line footer and a GOT IT button. Tapping outside the card still closes it.

## 3. Whack-a-Mole optimisations

**Fairness**
- Reaching 20 wins on that tap. Before, the check waited up to 0.1 s for the next tick, so a second player could still tie or overtake.
- A mole that has just started to duck (still more than half visible, about the first 0.13 s) can still be whacked (`HoleView.Whackable`).
- A tap in the gap between holes counts for the nearest hole if it is within 0.2 hole sizes and that hole has a mole up. Taps closer to an empty hole, or on empty ground, do nothing.
- A hole is reused only after it has fully sunk on every board, so a new critter never pops early on one board.
- Golden moles stay at least 0.6 s (was 0.4 s). This only changes late Hard play.

**Performance**
- A plain mole's mesh is no longer rebuilt every frame. Its shade is redrawn only when it moves.
- Empty holes skip their stencil mask, which means far fewer draw calls in 4P.
- Shape drawing (`Painter`, `Icons`) reuses buffers instead of allocating new ones.
- No LINQ and no per-tick allocations in the game loop. The timer pill redraws only when the shown second changes.

## 4. Haptics

| Event | Strength |
|---|---|
| Countdown 3, 2, 1 | Light |
| GO | Heavy |
| Whack: own mole | Light (was Medium) |
| Whack: someone else's mole | Light (was Error) |
| Whack: gold mole | Double Light (was Heavy) |
| Whack: bomb | Medium (was Error) |
| Round ends | Heavy |
| Winner's crown lands | Medium |
| Results buttons appear | Medium |
| Pause opens | Light |
| Home: pick player count | Light |
| Intro: PLAY | Medium |
| Haptics toggle switched | Medium |

The Home header toggle sets `Haptics.On`, which is saved between launches. When it is off, `Haptics.Play` does nothing. Haptics in the other games (Tap Race, Reaction, Quick Math) are unchanged.

## 5. New saved settings and shared pieces

**PlayerPrefs keys**
- `pm.haptics`: 1 or 0, default 1.
- `pm.bestof`: 1, 3 or 5, default 1.
- `pm.last`: the id of the last game played.

**Shared code**
- `Core/Glyphs.cs`: Pause, House, Replay, Sliders, Phone, Clock and SeatDot.
- `HudTrack`: the progress track and round pips.
- `ZoneHeader`:
  - `SetProgress(value, matchPoint)`
  - `SetLeader(on)`
  - `SetPips(done, total)`
  - `Highlight()`
  - a new `hasTarget` constructor option
- `MiniGame`:
  - `ScoreTarget`
  - `HudScores`
  - `Huds`
  - also `FinalScores`, `ReachedTarget`, `ZoneOf` and the static `Paused`
- `GameInfo`:
  - `Chip`
  - `Help` (`HelpRow[]`)
  - `HelpFooter`
- `AppRoot`:
  - `BestOf`
  - `SeriesWins`
  - also `WinsNeeded`, `ResetSeries()`, `LastPlayed` and the `ChangeSetup` route
- `Sfx`: the sound pool now rebuilds after an Editor Play-mode restart.

## 6. Deliberate deviations from the spec

- **Results "Games" circle became "SETUP".** Home already is the game list, so the second circle now returns to this game's intro, where you can change the level or best-of.
- **Zone bubbles are fainter.** They use `Darken 0.035` instead of the spec's 6% tone, so they don't compete with the moles.
- **Help-row icons use the side-view critter.** The gold-mole and bomb rows draw the approved side-view critter from the game (`HelpRow.HelpCritter`) instead of the round icon.

## 7. Unchanged on purpose

- Mole art and motion, the holes and the hats.
- Seat colours and seat positions.
- The font (Lilita One).
- The sound and music toggles.
- Game card colours and icons.
- The intro difficulty face and slider.
- The results crown and face hero.

## 8. How to try it

1. Open Home, pick the number of players, choose a game, and set the series chip if you want a best-of.
2. Press PLAY.
3. To pause during a round, tap the **II** on the seam between the players (top-left in 1P).
4. After the win moment, use REMATCH, HOME or SETUP.
