# Hot Potato
**Pitch:** One bomb with a hidden fuse sits in one player's zone. Pass it on before it blows. Whoever holds it at the BANG loses a life.

## Rules
- The bomb (reused Whack-a-Mole bomb art, bigger, with a face) starts with a random player. The fuse is 5-14 s, never shown; only cues are the spark flicker, a faster tick and a growing shake as it gets close.
- Tap your zone to throw it. 2P: to the other player. 3P/4P: tap = next player clockwise; swipe toward a zone = throw at that player.
- Each throw has a 0.4 s flight (cannot be re-thrown mid-flight). Fuse does NOT reset on throws.
- BANG: holder loses 1 of 3 lives (hearts in the score pill spot), screen shakes, new bomb + fresh fuse goes to the player who lost the life. Last player with lives wins. Max round ~60 s: a shrinking fuse range forces a finish.
- Sudden death: from 40 s fuses are 2-4 s.

## Players
- 1P: you vs a bot sitting in the top zone; bot throws back after a human-like random 0.3-1.2 s delay (shorter on PRO). Survive 3 rounds vs the bot.
- 2P: pass back and forth. 3P/4P: quadrants, swipe-to-aim (arrow trail + target ring in the preview).
- KID: 5 lives, longer fuses, bomb "ticks" louder (clear warning). PRO: 3 lives, fuses as short as 2 s, tick is quieter and irregular.

## Wi-Fi
- Host owns the fuse timer and bomb holder (authoritative). Clients send throw(target); host broadcasts holder, flight start and BANG with a tick timestamp. Each phone shows only its own zone: bomb present/absent, hearts of everyone as chips.

## Juice
- Whoosh on throw, rising tick, big BOOM + smoke ring on bang, bomb face goes wide-eyed near the end, heavy haptic on bang, light tap per throw, rumble that ramps while you hold it. Losing player's zone flashes bad-red and a heart pops.

## Reuse
- Bomb sprite from Whack-a-Mole (add eyes/smoke variants), zone scaffold, lives/hearts UI if present from other games, bot framework.

## Open questions
- Should the fuse be shown to anyone (e.g. rough "cooking" glow) on KID? Preview shows none.
- Tap = next clockwise in 3P/4P: ok with swipe as an optional aim, or swipe-only?
