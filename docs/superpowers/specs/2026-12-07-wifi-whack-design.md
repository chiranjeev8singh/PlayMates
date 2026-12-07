# Wi-Fi Whack-a-Mole: design

Date: 2026-12-07 · App: Huddle Up (Unity 6000.6.12f1, iOS) · Status: draft for approval

## Intent

A family in the same room, on the home Wi-Fi, wants to play Whack-a-Mole together with **everyone on their own iPhone**, using their whole screen as their board, instead of sharing one phone split into quarters. It should feel like the one-phone game with more room: the same rules, the same look, one shared race to the target.

## Goals
- 2–4 players, each on their own iPhone, all on the same Wi-Fi.
- **Finding a game is automatic.** Players tap Join and see the host's game in a list ("Dad's game · 2 players").
- **A join code always works as a backup.** The host shows a short code ("47-12") that can be typed in.
- One shared round: the same pop-ups as today. Every phone sees every player's score, the crown, "N TO GO" and match point, and gets the same results screen and series.
- It feels fair. A tap that looked on time on your own screen counts, even though your phone hears about each mole a moment after the host does.
- Rounds survive real life. If a phone drops off the Wi-Fi or is put to sleep mid-round, a bot plays that seat and the round carries on.

## Non-goals (for now)
- iPad layouts and Android: later. The network part must not rule Android out.
- Internet play, accounts and voice.
- The other three games (Tap Race, Reaction, Quick Math): they stay one-phone only.
- Spectators, or one phone carrying two Wi-Fi seats.
- Rejoining mid-round. A phone that drops can rejoin for the next round.

## Anti-goals (it fails even if it "works" when…)
- Joining feels like setting up a router: reading IP addresses, or several screens before anyone plays.
- Taps feel ignored or robbed on the non-host phones.
- One-phone play gets worse or changes in any way.
- It needs the paid Apple account. Everything must work with the free signing team.

## Constraints
- **Free Apple account.**
  - Not allowed: UDP broadcast or multicast discovery, which needs Apple's multicast entitlement.
  - Allowed: Bonjour (DNS-SD) advertising and browsing, plus normal unicast TCP/UDP.
  - Info.plist needs `NSLocalNetworkUsageDescription` and `NSBonjourServices` = `_huddleup._tcp`. iOS asks the user once ("Huddle Up would like to find devices on your local network").
- **Built in code:** the UI is built in code (uGUI + TMP, ShapeGraphic). No new UI frameworks.
- **The game logic is tied to the views.** A `HoleView` is a MonoBehaviour, and its animation state (`rise`, `upTime`, `grace`) decides `Whackable`. The game logic is `WhackAMoleGame` over `HoleView[][] Boards`. Each board gets the same pop-up (`Spawn` pops `Boards[p][slot]` for every p).
- **What's contested:** only the masked mischief mole (first to bop it takes it, via `SendBomb` → `Duck(grace:false)` on the others) and the race to the target.
- **Testing:** the Unity Editor on the Mac plus the user's one iPhone, on the same Wi-Fi. A real 3–4 phone test needs family phones.

## Approaches considered
1. **Join codes only.** Plain TCP sockets in C# and a short code. This is the least work, cross-platform, and works on the free account, but someone has to read out and type a code every time.
2. **Plain sockets plus Bonjour auto-discovery, with codes as a backup.** *(Chosen.)* A small iOS native plugin advertises and browses `_huddleup._tcp`; the game traffic is the same plain C# sockets as option 1. It's about a day more than 1, and Android needs its own discovery later (NSD), but the protocol is shared.
3. **Apple's GameKit or MultipeerConnectivity.** Discovery and transport come in one package, even without Wi-Fi, but it's iPhone-only for good, gives less control over timing, and is known for flaky sessions.

The user picked 2 and asked that the code option (1) stay available too. Locally simulating every game on each phone (lockstep) was rejected: phones would disagree about who bopped first.

## Design

### Roles
- **The host** taps *Host a Wi-Fi game*.
  - Its phone runs the real `WhackAMoleGame`: the authority for spawns, the bag, the bot logic, scores and the end of the round.
  - The host's player is seat 0.
- **Joiners** tap *Join*. Each gets the next seat in join order (seat colours P2, P3, P4).
  - Their phone does not run game logic. It draws one board and its header, and sends taps.

### Network
- **Transport:** TCP, one connection per joiner, holding Nagle's delay off (`NoDelay = true`). The host listens on a fixed port (47470); if it's taken, it tries the next few and advertises the one it got.
- **Messages:** small length-prefixed binary messages. A background thread reads and writes each socket and hands messages to the main thread through a queue. Nothing touches Unity objects off the main thread.
- **Keep-alive and clock:**
  - Ping/pong every 0.5 s.
  - The host keeps each joiner's smoothed round-trip time and clock offset. The smoothing uses the best of the last 8 samples, so a Wi-Fi hiccup doesn't skew it.
  - Two seconds without a message means the phone has dropped.
- **Messages from host to joiner:**
  - lobby state (seats, names, colours, difficulty, 2v2 on/off, per-seat Kid/Pro);
  - round start;
  - countdown;
  - for each board event (pop, duck, dent, whack): hole, kind, team and ticks, plus the points and effect kind for a whack;
  - HUD: all scores, timer, streaks, the crown or leader, "to go";
  - bombs sent or received;
  - round end with results data (scores, stat lines, awards, series);
  - pause and resume;
  - the host's choice after the round (rematch, back to lobby, end session).
- **Messages from joiner to host:**
  - hello (name, app version);
  - tap (hole index, joiner's game time);
  - pause request;
  - Kid/Pro choice for its own seat;
  - leave.
- **Version check:** the host refuses a joiner on another app version, with a friendly "update Huddle Up" message.

### Finding the game
- **Discovery:** a native iOS plugin (`Plugins/iOS/LanDiscovery.mm`, Network.framework or NSNetService).
  - The host advertises `_huddleup._tcp` with TXT entries: game name, players/max, app version and port.
  - Joiners browse and see a live list.
  - In the Editor and on other platforms, the plugin calls become no-ops.
- **Join code:** two numbers, the last two parts of the host's Wi-Fi IPv4 address (192.168.**47**.**12** → "47-12"). The joiner combines it with the first two parts of its own address. It's shown big on the host's lobby screen; Join has an *Enter code* button with a number pad.
- **Names:** each phone asks once for a first name (saved, changeable in the lobby). The host's game shows as "‹name›'s game".

### Screens and flow
1. **Choosing Wi-Fi play:** the Whack-a-Mole intro screen gets a second button under PLAY: **PLAY ON SEPARATE PHONES** (Wi-Fi icon). It leads to a small choice: *Host* or *Join*.
2. **Host lobby:**
   - the code, big;
   - player chips in seat colours with names, filling in as people join;
   - difficulty, 2v2 when there are 4 players, and each seat's Kid/Pro;
   - **START** once at least 2 are in.
   - The host can remove a player.
3. **Join screen:** a list of found games, an *Enter code* link, then "Waiting for ‹host› to start…" showing the lobby chips. Each joiner sets its own Kid/Pro there.
4. **Round:**
   - **Layout:** every phone, the host's included, shows **one board full-screen**, upright, with the one-phone solo layout's proportions.
   - **Scores:** a strip along the top shows every player's score pill in their colour and emblem, with the crown and "to go". Your own pill is the big one.
   - **Countdown:** all phones count down 3-2-1 from the same host start time, corrected for each clock offset.
5. **Results:**
   - The same results screen on every phone (winner, series, stat lines, awards).
   - The host gets REMATCH, LOBBY and END; joiners see "Waiting for ‹host›…" and follow.
6. **Pause:** any phone's pause button pauses everyone. Every phone shows the pause sheet; only the host can resume or quit for all, and a joiner can *Leave*.

### Making taps fair (lag compensation)
- A joiner sees each pop about one-way latency late, and its taps arrive about one-way latency late.
- **Recording:** the host keeps a short history for each remote seat's holes: when each critter was whackable, from the host's animation.
- **Judging a tap:** the host rewinds the tap to the joiner's view: arrival time minus the measured one-way latency, capped at 150 ms. A tap counts if the critter was whackable at that moment.
- **Late arrival:** if the critter has already been ducked by its timer on the host since then, a tap that was in time is still honoured.
- **Masked mole:** the earliest corrected time wins, decided within a 50 ms collection window.
- **Same game, unchanged:** the effects for a counted tap play on the joiner's phone. That phone shows the hit immediately (prediction) for a plain miss puff, but waits for the host for points.
- **Your call (builder):** a simpler first cut is fine if the Editor-plus-iPhone test feels fair. Measure before adding the full history.

### The host's own board and the hidden boards
- The host builds every seat's zone, so `Boards`, the bot logic and `SendBomb` work unchanged.
- It **shows only seat 0** full-screen. The other zones are kept alive but not drawn (for example, CanvasGroup alpha 0 and non-interactive, or off-screen), so the `HoleView` animation still runs and `Whackable` stays correct.
- Each of those boards' events is sent to its joiner.
- Hit effects for hidden seats are not drawn on the host.
- Sounds and buzzes for remote seats play on the joiner's phone, not the host's.

### Dropping out
- **Mid-round:**
  - A joiner that misses 2 s of pings is marked dropped, and its seat becomes a BOT at the current difficulty for the rest of the round.
  - Everyone sees a "P3 left" chip, and the HUD shows a bot face.
  - After the round, the seat is freed.
- **The host drops or quits:** every joiner gets a friendly "The game ended" and goes back to the Join screen.
- **Backgrounding:** on a joiner, sending the app to the background counts as dropping. On the host, it pauses everyone.

### Shared code changes
- `MiniGame` / `WhackAMoleGame`:
  - a way to mark seats as remote (their taps come from the network);
  - a hook that reports board events and HUD changes as they happen, so the host can send them;
  - a "visible seat" layout mode.
- **One-phone mode must stay exactly as it is.**
- A new `RemoteBoardView` on joiners reuses `HoleView`, `ZoneHeader`, `Fx` and `UIParticles` to replay events.
- Info.plist keys added in `Assets/Editor/IosBuildSettings.cs`.

## Testing
- **Edit-time tests:** the message encode/decode round trip, the join-code maths, and lag-compensation decisions with fake clocks.
- **One Editor:** a loopback test with host and joiner in the same process, over 127.0.0.1. Play a scripted round and check that scores, results and drops match.
- **Real network:** the Editor as host, the iPhone as joiner (by code, since the Editor has no Bonjour), and then the iPhone as host with the Editor joining by code.
- **Family phones:** a 3–4 phone test before calling it done.

## Left to the builder
- Exact message layouts, file and class names, and how the hidden zones are kept alive.
- Whether lag compensation needs the full history or a simple grace window is enough (measure first).
- The look of the lobby, join and score-strip screens, within the art bible (flat, tone-on-tone, Lilita One). **They must be previewed to the user before installing.**

## Calls made while writing this (the user can change any)
- **Bots:** in the lobby the host can add BOT seats (up to 4 seats in total). That way 2 phones can still have a 4-player round, and 2v2 can be 2 people plus 2 bots.
- **Seats:** the host is always seat 0 (P1, coral), and joiners take the next free seat. Seat colours and emblems work as they do today.
- **Difficulty and 2v2:** the host sets these. Each phone sets only its own Kid/Pro level.
- **Join code limits:** it assumes the phones share the first two parts of their Wi-Fi address (true for normal home routers). If they don't, the code screen accepts a full address too.
- **Sound and buzzes:** each phone plays the sounds and buzzes for its own board only. The big shared moments (countdown, win) play on every phone.
- **Version:** the network protocol version is sent in hello. A mismatch is refused before the lobby.
- **The Editor:** it can't advertise or browse Bonjour, so Editor testing uses the join code.
