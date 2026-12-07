# Wi-Fi Whack-a-Mole Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to carry out this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 2–4 family members play one Whack-a-Mole round together, each on their own iPhone over home Wi-Fi. Phones find each other automatically (Bonjour), with a join code as a backup.

**Architecture:**
- **Host phone:** runs the real `WhackAMoleGame` for every seat but shows only its own board, full screen. Board events (pop, duck, dent, whack, miss), HUD updates and round results are streamed to each joiner over TCP.
- **Joiner phone:** runs the same `WhackAMoleGame` in **puppet mode**. It has no spawning or scoring of its own; it replays the host's events on its own board, so every effect, sound and layout is the same code. Taps go back to the host, which judges them with lag compensation.
- **Networking:** a pure C# assembly (`PlayMates.Net`) that can be tested in EditMode without the game.

**Tech stack:**
- Unity 6000.6.12f1 (iOS, IL2CPP), uGUI + TMP built in code.
- `System.Net.Sockets` TCP.
- An Objective-C plugin using `NSNetService`/`NSNetServiceBrowser` for Bonjour.
- Unity Test Framework 1.8.0 (EditMode, NUnit).

**Spec:** `docs/superpowers/specs/2026-12-07-wifi-whack-design.md`. Read it first. Its "Calls made" section is binding.

## Global Constraints
- **Free Apple signing team (82GCY7PTDD).**
  - Not allowed: UDP broadcast or multicast, and any entitlement.
  - Allowed: Bonjour (`_huddleup._tcp`) and unicast TCP only.
- **Info.plist** gets `NSLocalNetworkUsageDescription` = "Huddle Up uses your Wi-Fi to find family games nearby and play together." and `NSBonjourServices` = [`_huddleup._tcp`].
- **TCP port:** 47470, falling back to 47471–47479; the advertised port is the one actually bound. Set `NoDelay = true` on every socket.
- **Protocol:** version `NetProtocol.Version = 1`, sent in Hello. On a mismatch the host replies Refuse("update") and closes the connection.
- **Timings:**
  - ping every 0.5 s;
  - a link is dropped after 2.0 s of silence;
  - connecting times out at 3.0 s;
  - the lag rewind is capped at 0.150 s;
  - the masked-mole race window is 0.050 s.
- **Join code:** the last two octets of the host's IPv4 address, shown as `"47-12"`. Joiners also accept `"4712"`-style input split as typed, and full dotted IPv4.
- **Seats:** seats 0..3; the host is seat 0, and joiners take the lowest free seat. The host can add or remove BOT seats; there are at most 4 seats.
- **Lobby settings:** the host sets difficulty and 2v2. Each phone sets its own Kid/Pro, via the existing `SeatLevels` values.
- **One-phone play must not change.**
  - Every new field defaults to today's behaviour: `ViewSeat = -1`, `Puppet = false`, `Observer = null`.
  - Rendered one-phone frames must match the pre-change captures.
- **Threading:** nothing touches Unity objects off the main thread. Socket threads only enqueue byte frames.
- **The art bible:** flat, tone-on-tone, Lilita One, no outlines. New screens are previewed to the user before any install.
- **Git:**
  - Work on branch `wifi-whack`.
  - Commit after each task, ending the message with the session's attribution lines.
  - Never push, build or install without the user saying "push".

## Review Focus
1. **Local Network permission refused** (or not yet answered): the Join list stays empty. The joiner should see "Can't see games? Allow Local Network for Huddle Up in Settings" after 4 s with nothing found, plus the code button. *Test: Task 7.*
2. **A phone tries to join while a round is running:** it must be refused politely ("Round in progress, try after this round") and must not get a seat mid-round. *Test: Task 3 (`Refuses_join_while_round_running`).*
3. **The host's phone is locked or the app backgrounded mid-round:** every joiner sees the pause sheet straight away, and play resumes for all when the host comes back. Joiners must not be dropped. *Test: Task 6.*
4. **A wrong join code, or a host that's gone:** connecting gives up after 3.0 s with "Couldn't find that game" and the screen stays usable. *Test: Task 3 (`Connect_to_nobody_times_out`).*
5. **A child mashing the screen** (20+ taps a second): each tap is judged once, taps on an already-hit critter are ignored, and the host frame rate doesn't sag. *Test: Task 5 (`Mashing_does_not_double_score`).*

---

### Task 1: Net assembly, message framing and messages

**Files:**
- Create: `Assets/Scripts/PlayMates/Net/PlayMates.Net.asmdef` (name `PlayMates.Net`, no references, `autoReferenced: true`)
- Create: `Assets/Scripts/PlayMates/Net/NetProtocol.cs`: the `Version` const, the `Msg : byte` enum, `NetWriter`, `NetReader`, `FrameReader`
- Create: `Assets/Scripts/PlayMates/Net/Messages.cs`: one struct per message with `void Write(NetWriter w)` and `static T Read(NetReader r)`
- Create: `Assets/Tests/EditMode/PlayMates.Net.Tests.asmdef` (references `PlayMates.Net`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, nunit.framework precompiled reference; Editor platform only; `defineConstraints: ["UNITY_INCLUDE_TESTS"]`)
- Test: `Assets/Tests/EditMode/ProtocolTests.cs`

**Interfaces (produced):**
- `NetWriter`: `Byte(byte)`, `Bool(bool)`, `Short(short)`, `Int(int)`, `Float(float)`, `Double(double)`, `Str(string)` (UTF-8, ushort length), `byte[] ToFrame(Msg type)` (4-byte little-endian length prefix covering type + payload).
- `NetReader(byte[] frame)`: the same getters plus `Msg Type`.
- `FrameReader`: `void Feed(byte[] buf, int count)` and `bool TryNext(out byte[] frame)`. It handles frames split over, or packed into, any number of `Feed` calls, and rejects lengths over 64 KiB by throwing `InvalidDataException`.
- **`Msg` values, with message structs and fields (all in the `PlayMates.Net` namespace):**
  - Joiner → host:
    - `Hello { int Proto; string Name; string AppVersion }`
    - `Tap { byte Hole }`
    - `PauseReq {}`
    - `SetLevel { byte Level }`
    - `Leave {}`
  - Host → joiner, connection and lobby:
    - `Welcome { byte Seat }`
    - `Refuse { string Reason }`. Reasons are `"update"`, `"full"` and `"inround"`.
    - `Lobby { byte Difficulty; bool Teams; SeatInfo[4] Seats }`, where `SeatInfo { byte State /*0 empty,1 human,2 bot,3 dropped*/; string Name; byte Level }`
  - Host → joiner, round:
    - `Start { byte Players; byte YourSeat; float DelaySeconds }`
    - `Board { byte Op /*0 pop,1 duck,2 dent,3 whack,4 miss*/; byte Hole; byte Kind; sbyte Team; short Ticks; sbyte Points; bool Grace }`
    - `Hud { short[] Scores; short Secs; bool Hurry; byte Streak; sbyte Leader }`
    - `Bomb { byte From; byte To }`
    - `RoundEnd { short[] Scores; string[] StatLines; byte[] AwardSeats; string[] AwardTitles; float Seconds }`
  - Host → joiner, pause and after the round:
    - `Paused { bool On }`
    - `After { byte Choice /*0 rematch,1 lobby,2 end*/ }`
  - Both ways: `Ping { double T }`, `Pong { double T; double HostNow }`.

- [ ] **Step 1: Write the failing tests** in `ProtocolTests.cs`:
  - `Every_message_round_trips()`: for each message, a populated instance written and read back is field-for-field equal (strings with "Mum ❤", arrays of length 4).
  - `FrameReader_handles_split_and_packed_frames()`: feed two frames concatenated, then one frame split over 3 `Feed` calls one byte at a time. Expect exactly 3 frames, in order and unchanged.
  - `FrameReader_rejects_huge_length()`: feed a header claiming 70000 bytes. Expect `InvalidDataException`.
- [ ] **Step 2: Run** `unity test --mode EditMode --filter ProtocolTests ~/PlayMatesUnity`. Expected: compile failure or FAIL.
- [ ] **Step 3: Implement** `NetProtocol.cs` and `Messages.cs` with exactly the names above.
- [ ] **Step 4: Run** the same command. Expected: 3 tests PASS. Also run `unity recompile`; expected 0 errors.
- [ ] **Step 5: Commit**: `git checkout -b wifi-whack`, then add both folders and commit "Wi-Fi: net assembly, framing and messages".

### Task 2: Join codes, clock sync, lag judge

**Files:**
- Create: `Assets/Scripts/PlayMates/Net/JoinCode.cs`, `ClockSync.cs`, `LagJudge.cs`
- Test: `Assets/Tests/EditMode/NetLogicTests.cs`

**Interfaces (produced):**
- `static class JoinCode`:
  - `string FromAddress(IPAddress host)` → `"47-12"`;
  - `bool TryResolve(string typed, IPAddress self, out IPAddress host)`. It accepts `"47-12"`, `"47 12"` and `"47.12"`, plus a full `"192.168.47.12"`. It rejects anything outside 0–255 and empty input.
- `class ClockSync`:
  - `void AddSample(double sentLocal, double hostNow, double recvLocal)`;
  - `double Rtt` and `double OneWay => Rtt / 2`;
  - `double Offset` (host − local). Use the sample with the smallest RTT among the last 8.
- `class LagJudge(int holes)`:
  - `void Opened(int hole, double t)` and `void Closed(int hole, double t)`;
  - `bool WasWhackable(int hole, double t)`, which keeps the last 2 s of intervals per hole;
  - `static double Rewind(double arrival, double oneWay) => arrival - Math.Min(oneWay, 0.150)`.
- `class MischiefRace`:
  - `void Claim(int seat, double correctedT, double now)`;
  - `bool TryResolve(double now, out int winner)`, which resolves 0.050 s after the first claim to the earliest corrected time (lower seat on ties);
  - `void Reset()`.

- [ ] **Step 1: Write the failing tests:**
  - `JoinCode_round_trips_and_resolves()`:
    - `FromAddress(192.168.47.12)=="47-12"`;
    - `TryResolve("47-12", self 192.168.47.3)` gives 192.168.47.12;
    - `TryResolve("10.0.0.9", any)` gives 10.0.0.9;
    - `TryResolve("300-1", …)` and `TryResolve("", …)` are false.
  - `ClockSync_uses_best_sample()`:
    - samples with RTT 0.20, 0.04 and 0.30 give `Rtt == 0.04` and the matching `Offset`;
    - after 8 newer samples of RTT 0.10, `Rtt == 0.10`.
  - `LagJudge_rewinds_within_cap()`:
    - opened 1.00, closed 1.50;
    - `WasWhackable(h, Rewind(1.56, 0.08))` is true;
    - `WasWhackable(h, Rewind(1.70, 0.50))` is false (the cap is 0.15, so the rewound time is 1.55, after it closed).
  - `MischiefRace_picks_earliest_within_window()`:
    - claims seat 2 at t=1.010 and seat 1 at t=1.000, both made at now=1.02;
    - `TryResolve(1.05)` is false and `TryResolve(1.071)` gives winner 1.
- [ ] **Step 2: Run** `unity test --mode EditMode --filter NetLogicTests ~/PlayMatesUnity`. Expected: FAIL.
- [ ] **Step 3: Implement** the three files.
- [ ] **Step 4: Run** again. Expected: 4 PASS.
- [ ] **Step 5: Commit** "Wi-Fi: join codes, clock sync, lag judge".

### Task 3: TCP transport (host, client, link)

**Files:**
- Create: `Assets/Scripts/PlayMates/Net/NetLink.cs`, `NetHost.cs`, `NetClient.cs`
- Test: `Assets/Tests/EditMode/LoopbackTests.cs`

**Interfaces (produced):**
- `class NetLink`:
  - wraps one `TcpClient`, with a background reader thread feeding a `FrameReader` into a `ConcurrentQueue<byte[]>`;
  - `void Send(byte[] frame)` uses a background writer, so it never blocks the caller;
  - `bool TryReceive(out NetReader msg)`;
  - `bool Alive` goes false on a socket error, `Close()` or 2.0 s without any frame (checked in `Tick(double now)`);
  - `double LastHeard`, `ClockSync Clock`, `void Close()`.
- `class NetHost`:
  - `int Start()` binds 47470–47479 and returns the port, or throws `SocketException` if all 10 are busy;
  - `bool AcceptPending(out NetLink link)`;
  - `void Stop()`.
- `class NetClient`: `static Task<NetLink> Connect(IPAddress ip, int port, double timeoutSeconds = 3.0)` returns null on timeout or refusal.

- [ ] **Step 1: Write the failing tests** (each runs both ends on 127.0.0.1 with port `NetHost.Start()`, polling in a loop of at most 3 s):
  - `Hello_gets_welcome()`: the client sends Hello. The host reads it and sends Welcome{Seat=1}. The client reads seat 1.
  - `Taps_arrive_in_order()`: 50 Tap frames with holes 0..8 repeated arrive in order and complete.
  - `Closed_client_is_detected()`: after `client.Close()`, the host-side link has `Alive == false` within 2.5 s.
  - `Connect_to_nobody_times_out()`: `Connect(127.0.0.1, 47499, 3.0)` returns null in under 3.5 s.
  - `Refuses_join_while_round_running()`: drives the session-level rule that Task 6 implements, through `HostLobby` (Task 6), and is marked `[Ignore("enabled in Task 6")]` until then.
- [ ] **Step 2: Run** `unity test --mode EditMode --filter LoopbackTests ~/PlayMatesUnity`. Expected: FAIL.
- [ ] **Step 3: Implement** the three classes. Start threads as background threads, and make `Close()` idempotent.
- [ ] **Step 4: Run** again. Expected: 4 PASS, 1 ignored. Then enter and exit Play mode once and check the console for leaked-thread errors; there should be none.
- [ ] **Step 5: Commit** "Wi-Fi: TCP host/client links".

### Task 4: Bonjour discovery plugin and Info.plist keys

**Files:**
- Create: `Assets/Plugins/iOS/LanDiscovery.mm` (iOS only in the importer)
- Create: `Assets/Scripts/PlayMates/Net/Discovery.cs`
- Modify: `Assets/Editor/IosBuildSettings.cs`, adding the two plist keys from Global Constraints

**Interfaces (produced):**
- **C exports:**
  - `void hu_advertise(const char* name, int port, const char* txt)`, where `txt` is `"players=2/4;v=1;n=Dad"`;
  - `void hu_stop_advertise()`;
  - `void hu_browse_start()` and `void hu_browse_stop()`;
  - `const char* hu_browse_json()`, a malloc'd UTF-8 JSON array `[{"name","ip","port","txt"}]` that only lists resolved IPv4 services.
- **`static class Discovery`:**
  - `Advertise(string name, int port, string txt)`, `StopAdvertise()`;
  - `StartBrowse()`, `StopBrowse()`;
  - `List<FoundGame> Found()`, where `FoundGame { string Name; IPAddress Ip; int Port; int Players; int Max; int Version; string HostName }`.
  - The `[DllImport("__Internal")]` calls are compiled only under `UNITY_IOS && !UNITY_EDITOR`. Everywhere else they're no-ops and `Found()` returns an empty list.
  - `FoundGame.Parse(string json)` is pure C#.
- Test: add `Discovery_parses_json()` to `NetLogicTests.cs`. Two entries, one with a malformed txt, give 2 games; the malformed one gets `Players=0, Max=4`.

- [ ] **Step 1: Write** `Discovery_parses_json`, run it, and see it FAIL.
- [ ] **Step 2: Implement** `Discovery.cs` and `LanDiscovery.mm`.
  - Use NSNetService on the main run loop.
  - Resolve each found service with a 5 s timeout and pick its IPv4 address from `addresses`.
  - Remove a service from the list when it's lost.
- [ ] **Step 3: Run** the test (PASS). Then do a Unity iOS build (`BuildPipeline.BuildPlayer` to `Builds/iOS`) and an `xcodebuild … build`. Both must succeed. Then `PlistBuddy -c "Print :NSBonjourServices:0" Builds/iOS/Info.plist` must print `_huddleup._tcp`.
- [ ] **Step 4: Commit** "Wi-Fi: Bonjour discovery plugin and plist keys". The on-device check happens in Task 8.

### Task 5: Game support: view seat, observer, puppet mode, remote taps

**Files:**
- Modify: `Assets/Scripts/PlayMates/Core/MiniGame.cs` (Init/Layout, touch routing, countdown)
- Modify: `Assets/Scripts/PlayMates/Games/WhackAMoleGame.cs`
- Create: `Assets/Scripts/PlayMates/Games/IWhackObserver.cs`
- Create: `Assets/Scripts/PlayMates/Games/ScoreStrip.cs`

**Interfaces (produced):**
- **`MiniGame`:**
  - `public int ViewSeat = -1`. When it's ≥ 0, `Init` still builds every zone. Zone `ViewSeat` fills the play area upright, laid out like solo, with `Compact` false. The other zones have the same size but get a `CanvasGroup { alpha = 0, blocksRaycasts = false, interactable = false }` and stay active.
  - Touches are routed only to `ViewSeat`, and only `ViewSeat`'s zone shows the countdown.
  - `public bool Shows(int seat) => ViewSeat < 0 || seat == ViewSeat`.
- **`IWhackObserver`:**
  - `void Pop(int seat, int hole, Icons.Critter kind, int team, int ticks)`;
  - `void Duck(int seat, int hole, bool grace)`;
  - `void Dent(int seat, int hole)`;
  - `void Whack(int seat, int hole, Icons.Critter kind, int team, int points)`;
  - `void Miss(int seat, int hole)`;
  - `void Hud()` (called after scores, timer or streaks change);
  - `void Bomb(int from, int to)`.
- **`WhackAMoleGame`, new members:**
  - `public IWhackObserver Observer` is called wherever a `HoleView` method is called today.
  - `public bool Puppet` (no `Step` or `Spawn`, no bots, no scoring; the timer comes from `ApplyHud`).
  - **Puppet entry points:** `ApplyPop(int hole, Icons.Critter kind, int team, int ticks)`, `ApplyDuck(int hole, bool grace)`, `ApplyDent(int hole)`, `ApplyWhack(int hole, Icons.Critter kind, int team, int points)`, `ApplyMiss(int hole)`, `ApplyHud(short[] scores, int secs, bool hurry, int streak, int leader)`, `ApplyBomb(int from, int to)`. Each acts on board `ViewSeat`.
  - `public Action<int> TapOut`: in puppet mode, a touch on hole h calls `TapOut(h)` instead of scoring. If the hole is empty locally, it plays the miss puff immediately.
  - **Host-side helpers:**
    - `public void RemoteTap(int seat, int hole, double oneWay)` judges via `LagJudge`, with a per-seat judge fed from `Pop`/`Duck` timestamps (`Time.unscaledTimeAsDouble`), then calls the existing `WhackHole` path. A masked mole goes through `MischiefRace`.
    - `public void MakeBot(int seat)` sets the level to Bot, `anyBot = true` and `humans--`.
    - `public string[] StatLines()` and `public (int seat, string title)[] Awards()` expose what results need.
  - **Refactor:** the effects code in `WhackHole` (the switch on `hv.Kind`) becomes `void PlayHit(int player, HoleView hv, int pts)`, used by both the local path and `ApplyWhack`. Every effect, sound and buzz is guarded by `Shows(player)`.
- **`ScoreStrip`:** `static ScoreStrip Create(RectTransform parent, int players, int mySeat)`, `void Set(int[] scores, int leader, int target)`. It shows one tone pill per seat (emblem + score), with the leader crowned and `mySeat` larger. It's placed above the header when `ViewSeat ≥ 0`.

- [ ] **Step 1: Capture the one-phone baseline** before changing code. Use `sim whack 1`, `sim whack 2` and `sim whack 4`, each with bots and `UnityEngine.Random.InitState(42)`, frozen at 6.0 s (the scratchpad helpers). Save them as `Screenshots/base_w1/w2/w4.png`.
- [ ] **Step 2: Implement** the members above in `MiniGame.cs`, `WhackAMoleGame.cs`, `IWhackObserver.cs` and `ScoreStrip.cs`.
- [ ] **Step 3: Check one-phone play is unchanged.**
  - Recapture the same three frames with the same seed. The pixel difference from the baseline must be empty, or limited to bob/animation phase, checked by eye.
  - Run an all-bot 2-player round to the end. There should be 0 console errors.
- [ ] **Step 4: Mirror test in one Editor, without the network.**
  - Create a host game with `ViewSeat=0, PlayerCount=2`, seat 1 a bot, and an `Observer` that forwards seat 1's events straight to a second `WhackAMoleGame` with `Puppet=true, ViewSeat=1`, placed in a hidden canvas.
  - Run for 15 s. Seat 1's `Up`/`Kind` on every hole must be identical between host and puppet at each 0.5 s check, and the puppet's HUD scores must equal the host's.
- [ ] **Step 5: `Mashing_does_not_double_score`** (scripted in Play mode via `script eval`).
  - Pop a mole on seat 1 and call `RemoteTap(1, h, 0.03)` 25 times within one frame.
  - Expect the score to go up by exactly 1, `taps` up by 1, and no exception.
- [ ] **Step 6: Commit** "Wi-Fi: game view seat, observer, puppet mode, remote taps".

### Task 6: Wi-Fi session (lobby, rounds, drops, pause)

**Files:**
- Create: `Assets/Scripts/PlayMates/Net/HostLobby.cs` (pure C#: seat assignment and the join rules; in the Net assembly so it's testable)
- Create: `Assets/Scripts/PlayMates/App/WifiSession.cs` (a MonoBehaviour on the AppRoot object: owns the `NetHost`/`NetLink`s, pumps messages each frame, pings, hands off to the game or screens)
- Create: `Assets/Scripts/PlayMates/App/HostRelay.cs` (`IWhackObserver` → messages for each seat's link)
- Modify: `Assets/Scripts/PlayMates/Screens/GameHost.cs`: a network round setup in `NewRound`, results from `RoundEnd` on joiners, host-only rematch/lobby/end buttons, pause broadcast, and a "waiting for ‹host›" bar for joiners
- Modify: `Assets/Scripts/PlayMates/App/AppRoot.cs`: `ShowWifi(GameInfo game)`, plus an `OnApplicationPause` hookup to `WifiSession`
- Test: `Assets/Tests/EditMode/LoopbackTests.cs`: enable `Refuses_join_while_round_running`, and add `Lobby_assigns_lowest_free_seat` and `Version_mismatch_refused`

**Interfaces (produced):**
- **`HostLobby`:**
  - `int Join(string name)`: returns a seat, or −1 with `Reason` set to `"full"` or `"inround"`;
  - `void Leave(int seat)`, `void AddBot()`, `void RemoveSeat(int seat)`;
  - `bool InRound`, `SeatInfo[] Seats`;
  - `bool CanStart => humans+bots >= 2`.
- **`WifiSession`:**
  - `static WifiSession I`;
  - `enum Role { None, Host, Joiner }`, `Role Current`;
  - `string MyName` (PlayerPrefs `hu.name`);
  - **Host side:**
    - `void HostStart()` binds, advertises `"<MyName>'s game"` and shows the code;
    - `void JoinCode(string typed)` and `void Join(FoundGame g)`;
    - `void StartRound(GameInfo g, int difficulty)` (host only);
    - `void After(byte choice)` (host only);
  - **Joiner side:** `void RequestPause()`, `void SetMyLevel(byte level)`;
  - `void LeaveSession()`;
  - **Events:** `event Action LobbyChanged`, `event Action<string> Problem` (friendly text), `event Action<StartInfo> RoundStarting`.
- **Rules (pinned):**
  - **Starting a round:** the host sends `Start` with `DelaySeconds = 1.0 + max(OneWay)`. Joiners begin their countdown after `DelaySeconds − myOneWay`, and the host after `DelaySeconds`.
  - **A dropped joiner mid-round:** the host calls `MakeBot(seat)` and shows "P3 left" (`Fx.FloatText` on the host's view zone).
  - **The host's app goes to the background:** it sends `Paused{On=true}` before suspending. Joiners show the pause sheet.
  - **A joiner's app goes to the background:** it sends `Leave` and gets treated as dropped.
  - **Host gone:** joiners get `Problem("The game ended")` and are taken to the join screen.

- [ ] **Step 1: Write the failing tests:**
  - `Lobby_assigns_lowest_free_seat`: join A gets 1, B gets 2, A leaves, C gets 1.
  - `Refuses_join_while_round_running`: `InRound=true`, then `Join` gives −1 and `Reason=="inround"`.
  - `Version_mismatch_refused`: Hello with Proto 99 over loopback gets Refuse("update").
- [ ] **Step 2: Run** `unity test --mode EditMode --filter LoopbackTests`. Expected: the 3 new tests FAIL.
- [ ] **Step 3: Implement** `HostLobby`, `WifiSession`, `HostRelay`, and the `GameHost`/`AppRoot` changes.
- [ ] **Step 4: Run** the tests. Expected: all LoopbackTests PASS.
- [ ] **Step 5: In-Editor end-to-end over 127.0.0.1.**
  - Start a host session and a second `WifiSession` joiner in the same Play mode. Add `[SerializeField] bool loopbackJoiner` for this; it's off in builds.
  - Play a 2-player round with seat 1 driven by scripted `RemoteTap`s from the joiner side.
  - The round ends with identical `RoundEnd.Scores` on both, rematch works, and there are 0 console errors.
  - Then close the joiner's link mid-round. Within 2.5 s, seat 1 must be a bot on the host and the round must finish.
  - Host pause: `OnApplicationPause(true)` on the host gives the joiner a `Paused` sheet within 0.5 s.
- [ ] **Step 6: Commit** "Wi-Fi: session, lobby, relay, drops and pause".

### Task 7: Screens (Wi-Fi button, host lobby, join, name, score strip)

**Files:**
- Modify: `Assets/Scripts/PlayMates/Screens/GameIntro.cs`: under PLAY, add a secondary button **PLAY ON SEPARATE PHONES** with a Wi-Fi glyph. It's shown only when `info.Id == "whack"`.
- Create: `Assets/Scripts/PlayMates/Screens/WifiScreen.cs`. One screen with these states:
  - `Choose` (Host / Join);
  - `Name` (TMP_InputField, asked once);
  - `HostLobby`: the big code, game name, 4 seat chips in seat colours (name or BOT, Kid/Pro chip), +BOT, the difficulty slider, the 2v2 toggle at 4 seats, and START;
  - `JoinList`: found games, "Enter code", and the permission hint after 4 s with nothing found;
  - `CodePad`: a number pad and a dash, CONNECT, and "Couldn't find that game";
  - `Waiting`: the seat chips, own Kid/Pro, and "Waiting for ‹host› to start…".
- Create: `Assets/Scripts/PlayMates/Core/Glyphs.cs` addition `Wifi(Painter p, Rect r, Color col)`.

- [ ] **Step 1: Build the screens.** Copy is pinned:
  - **Buttons and titles:** "PLAY ON SEPARATE PHONES", "HOST A GAME", "JOIN A GAME", "Your name", "Enter code", "START", "+ BOT".
  - **Join code label:** "Join code".
  - **Waiting:** "Waiting for {host} to start…".
  - **Permission hint:** "Can't see any games? Allow Local Network for Huddle Up in Settings, or enter the code."
  - **Errors:** "Couldn't find that game", "Round in progress, try after this round", "Please update Huddle Up", "The game ended".
- [ ] **Step 2: Preview captures** at 1290×2796 with the simulated safe area, saved to `~/PlayMatesUnity-design/wifi/`. Capture:
  - the intro with the new button;
  - Choose;
  - the host lobby with 1 joiner and 1 bot;
  - the join list with 2 fake games (injected via `Discovery` test data);
  - the code pad with an error;
  - Waiting;
  - a host-view round with the score strip;
  - a joiner-view round.
  Send them to the user and **wait for approval**. Apply requested changes and re-preview until approved.
- [ ] **Step 3:** Run one-phone Whack-a-Mole (2 players, bots) end to end once more. There should be 0 console errors and the intro should match the baseline apart from the new button.
- [ ] **Step 4: Commit** "Wi-Fi: screens".

### Task 8: Real-device checks (after the user says "push")

**Files:** none new (fixes go in the task they belong to).

- [ ] **Step 1:** On "push", merge `wifi-whack` into main, push, build and install (the usual iOS pipeline).
- [ ] **Step 2: Editor as host, iPhone as joiner.**
  - Mac and phone on the same Wi-Fi. The Editor hosts, and the phone joins by code.
  - Expect the Local Network prompt on the phone. Play 2 rounds.
  - Check: taps feel on time, scores match, rematch works, and a phone lock mid-round gives a bot within 2.5 s.
- [ ] **Step 3: Bonjour from the phone.**
  - The phone hosts. On the Mac, `dns-sd -B _huddleup._tcp` lists "‹name›'s game".
  - The Editor joins by the phone's code. Play a round.
- [ ] **Step 4: Bonjour list on the phone.**
  - With the Editor hosting, run `dns-sd -R "Test's game" _huddleup._tcp local 47470 players=1/4 v=1 n=Test` on the Mac.
  - The phone's Join list shows "Test's game" and joins the Editor.
- [ ] **Step 5: Hand-off to the user.** Write a short family-test checklist covering 3–4 phones, a mid-round drop, a host lock, a wrong code, and Local Network denied (then re-allowed). Update `project-playmates-game.md` in memory.
