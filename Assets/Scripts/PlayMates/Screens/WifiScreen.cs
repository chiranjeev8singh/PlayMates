using System;
using System.Collections;
using System.Collections.Generic;
using PlayMates.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// Playing on separate phones: host or join a Wi-Fi game, give your name once, then wait in the lobby.
    /// Built like the game intro: the game's colour panel on top (back circle, title, the game's name), the
    /// light Paper area below with white cards and pills, seat chips in the seat colours, and a big green
    /// START or CONNECT. One screen with six states (<see cref="State"/>); the network is
    /// <see cref="WifiSession"/>, and the round itself is AppRoot's job once the host starts it.
    /// </summary>
    public class WifiScreen : MonoBehaviour
    {
        public enum State { Choose, Name, HostLobby, JoinList, CodePad, Waiting }
        enum Via { Host, List, Code }

        /// <summary>Back out to the game's intro (the session is already left).</summary>
        public event Action Back;
        public State Current { get; private set; }
        public GameInfo Info { get; private set; }

        const float HeaderH = 196;
        const float HintAfter = 4f;
        /// <summary>The host's "friends can't join?" hint waits longer: typing a code takes a moment.</summary>
        const float HostHintAfter = 12f;
        /// <summary>What to do when iOS's Local Network permission was refused (or never answered).</summary>
        const string LocalNetworkTip = "Allow Local Network for Huddle Up in Settings";
        static readonly Color Green = Palette.Hex(0x3DBE7A);          // the PLAY button's green
        static readonly Color Off = Palette.Hex(0xB9C2D6);            // the slider track: "not yet"
        static readonly Color StageTone = Palette.Hex(0xDCEAF8);      // a shade of Paper (as on Home)
        static readonly Color DockTone = Palette.Hex(0x3B4475);       // a shade of Ink (as on Home)

        // Kept between visits, so an error lands back where it came from and a typed code survives.
        static Via via = Via.Host;
        static string left = "", right = "", full = "";
        static bool fullMode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { via = Via.Host; left = right = full = ""; fullMode = false; }

        WifiSession session;
        RectTransform body;
        TextMeshProUGUI title;
        string error;
        bool busy;              // joining: waiting to hear back
        State afterName;        // where the Name step goes next
        bool renaming;          // the Name step is changing the name mid-session
        float enteredAt;

        // Per-state parts that refresh in place.
        RectTransform seatsArea, controlsArea, listArea;
        ChunkyBox startBox;
        TextMeshProUGUI levelWord, codeText, busyLabel, hostCode;
        LevelSlider slider;
        TMP_InputField nameField;
        ShapeGraphic searching;
        TextMeshProUGUI permissionHint;
        string shownGames;
        float nextPoll;
        readonly List<FoundGame> rows = new List<FoundGame>();

        public static WifiScreen Create(RectTransform parent, GameInfo info, WifiSession session)
        {
            var rt = UI.Rect("Wifi", parent).Stretch();
            var s = rt.gameObject.AddComponent<WifiScreen>();
            s.Info = info;
            s.session = session;
            s.Build(rt);
            return s;
        }

        void Build(RectTransform root)
        {
            var col = Info.Color;
            UI.Box(root, Palette.Paper, 0, "Background");
            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            // The game's colour panel, as on the intro: it runs up under the status bar, rounded at the bottom.
            var panel = UI.Rect("Panel", safe).TopStrip(HeaderH);
            UI.Shape(panel, (p, r) =>
            {
                var big = new Rect(r.x, r.y, r.width, r.height + 400);
                p.RoundedRect(big, 56, col);
                GameIntro.PaintBubbles(p, new Rect(r.x, r.y, r.width, r.height + 110), Palette.Darken(col, 0.1f));
            }, "Panel");

            var backRT = UI.Rect("Back", panel);
            backRT.anchorMin = backRT.anchorMax = backRT.pivot = new Vector2(0, 1);
            backRT.sizeDelta = new Vector2(84, 84);
            backRT.anchoredPosition = new Vector2(20, -16);
            var back = UI.Button(backRT, null, Palette.Cream, 0, 42, 6, "Button");
            UI.Shape(back.Content, (p, r) => Icons.Back(p, r, col), "Chevron");
            back.Clicked += OnBack;

            title = UI.Text(panel, "", 62, Palette.Cream, TextLook.Outline, "Title");
            title.rectTransform.TopStrip(84);
            title.rectTransform.offsetMin = new Vector2(124, -100);
            title.rectTransform.offsetMax = new Vector2(-124, -16);
            title.enableAutoSizing = true;
            title.fontSizeMin = 26;
            title.fontSizeMax = 62;

            // The game, with a Wi-Fi mark: "(( WHACK-A-MOLE".
            var game = UI.Rect("Game", panel).TopStrip(48);
            game.offsetMin = new Vector2(0, -160);
            game.offsetMax = new Vector2(0, -112);
            string gameName = Info.Title.ToUpperInvariant();
            var gameText = UI.Text(game, gameName, 32, Palette.A(Palette.Cream, 0.92f), TextLook.Outline, "Name");
            float gw = gameText.GetPreferredValues(gameName).x;
            gameText.rectTransform.anchoredPosition = new Vector2(24, 0);
            var mark = UI.Shape(game, (p, r) => Glyphs.Wifi(p, r, Palette.A(Palette.Cream, 0.92f)), "Glyph");
            mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            mark.rectTransform.sizeDelta = new Vector2(42, 42);
            mark.rectTransform.anchoredPosition = new Vector2(-gw / 2 - 3, 4);

            body = UI.Rect("Body", safe).Stretch(26, 0, 26, HeaderH + 26);

            session.LobbyChanged += OnLobbyChanged;
            Go(Initial());
        }

        /// <summary>Where to start: the live session's state, or where the last problem happened.</summary>
        State Initial()
        {
            if (session.Current == WifiSession.Role.Host) return State.HostLobby;
            if (session.Current == WifiSession.Role.Joiner)
            {
                if (JoinedIn) return State.Waiting;
                busy = true;
                return via == Via.Code ? State.CodePad : State.JoinList;
            }
            if (!string.IsNullOrEmpty(session.LastProblem))
            {
                error = session.LastProblem;
                session.ClearProblem();   // shown once
                return ProblemState();
            }
            return State.Choose;
        }

        bool JoinedIn => session.Joiner != null && session.Joiner.Current == JoinerSession.Phase.In && session.Joiner.HasLobby;

        State ProblemState() => via == Via.Host ? State.Choose : via == Via.Code ? State.CodePad : State.JoinList;

        void OnDestroy()
        {
            if (session == null) return;
            session.LobbyChanged -= OnLobbyChanged;
            if (Current == State.JoinList) session.StopBrowse();
        }

        // ── Navigation ───────────────────────────────────────────────────────────────

        void Go(State s)
        {
            if (Current == State.JoinList && s != State.JoinList) session.StopBrowse();
            Current = s;
            enteredAt = Time.unscaledTime;
            for (int c = body.childCount - 1; c >= 0; c--) Destroy(body.GetChild(c).gameObject);
            seatsArea = controlsArea = listArea = errorRT = null;
            startBox = null; levelWord = codeText = busyLabel = permissionHint = hostCode = null;
            slider = null; nameField = null; searching = null; shownGames = null; waitingLine = null;
            title.text = TitleFor(s);
            switch (s)
            {
                case State.Choose: BuildChoose(); break;
                case State.Name: BuildName(); break;
                case State.HostLobby: BuildHostLobby(); break;
                case State.JoinList: BuildJoinList(); break;
                case State.CodePad: BuildCodePad(); break;
                case State.Waiting: BuildWaiting(); break;
            }
        }

        string TitleFor(State s)
        {
            switch (s)
            {
                case State.Choose: return "PLAY ON SEPARATE PHONES";
                case State.HostLobby: return "HOST A GAME";
                case State.Name:
                    bool hosting = renaming ? session.Current == WifiSession.Role.Host : afterName == State.HostLobby;
                    return hosting ? "HOST A GAME" : "JOIN A GAME";
                default: return "JOIN A GAME";
            }
        }

        void OnBack()
        {
            switch (Current)
            {
                case State.Choose: Leave(); break;
                case State.Name: Go(renaming ? LobbyState() : State.Choose); break;
                case State.JoinList: StopJoining(); error = null; Go(State.Choose); break;
                case State.CodePad: StopJoining(); error = null; Go(State.JoinList); break;
                default: Leave(); break;   // the lobby or waiting: leave the game
            }
        }

        State LobbyState() => session.Current == WifiSession.Role.Host ? State.HostLobby : State.Waiting;

        void StopJoining()
        {
            if (busy) session.LeaveSession();
            busy = false;
        }

        void Leave()
        {
            session.StopBrowse();
            session.LeaveSession();
            Back?.Invoke();
        }

        /// <summary>The session ended with a problem (AppRoot passes it on): show it where it belongs.</summary>
        public void ShowProblem(string text)
        {
            session.ClearProblem();
            error = text;
            busy = false;
            var to = Current == State.Choose || Current == State.JoinList || Current == State.CodePad ? Current : ProblemState();
            Go(to);
            Haptics.Play(Haptics.Kind.Medium);
        }

        void OnLobbyChanged()
        {
            if (this == null || body == null) return;
            switch (Current)
            {
                case State.HostLobby:
                    if (session.Current == WifiSession.Role.Host) RefreshLobby();
                    break;
                case State.Waiting:
                    if (JoinedIn) RefreshLobby();
                    break;
                case State.JoinList:
                case State.CodePad:
                    if (busy && JoinedIn) { busy = false; error = null; Go(State.Waiting); }
                    else if (busy && session.Current == WifiSession.Role.None) StopBusy();
                    break;
            }
        }

        /// <summary>The join attempt ended without a word (a problem, if any, rebuilds the screen after):
        /// the keypad, CONNECT and the list rows take taps again.</summary>
        void StopBusy()
        {
            busy = false;
            if (busyLabel != null) busyLabel.alpha = 1f;
            busyLabel = null;
            if (Current == State.CodePad) ShowCode();
            else shownGames = null;   // redraw the rows without the busy one
        }

        /// <summary>Host or Join picked: ask for a name the first time, then go on.</summary>
        void Pick(State next)
        {
            error = null;
            if (!session.HasName) { afterName = next; renaming = false; Go(State.Name); return; }
            Enter(next);
        }

        void Enter(State next)
        {
            if (next == State.HostLobby)
            {
                via = Via.Host;
                session.HostStart();
                if (session.Current != WifiSession.Role.Host) return;   // the problem is already on screen
                session.SetDifficulty(Mathf.Clamp(PlayerPrefs.GetInt($"pm.diff.{Info.Id}", 1), 0, 2));
                session.SetTeams(AppRoot.Instance != null && AppRoot.Instance.Teams);
            }
            Go(next);
        }

        void Update()
        {
            if (body == null) return;
            if (Current == State.JoinList) UpdateList();
            if (busyLabel != null) busyLabel.alpha = 0.75f + 0.25f * Mathf.Cos(Time.unscaledTime * 4f);
            if (Current == State.HostLobby && permissionHint != null)
                permissionHint.gameObject.SetActive(!session.NoWifi && NobodyJoined() && Time.unscaledTime - enteredAt >= HostHintAfter);
        }

        /// <summary>Host: no other phone has joined yet (bots don't count).</summary>
        bool NobodyJoined()
        {
            var hl = session.HostLobby;
            return hl != null && hl.Humans <= 1;
        }

        // ── Choose: HOST A GAME / JOIN A GAME ────────────────────────────────────────

        void BuildChoose()
        {
            const float cardH = 340, gap = 28;
            var host = Band(body, "Host", 8, cardH);
            ChoiceCard(host, "HOST A GAME", Palette.Ink, Palette.Cream, DockTone, PaintHostArt, () => Pick(State.HostLobby), 0);
            var join = Band(body, "Join", 8 + cardH + gap, cardH);
            ChoiceCard(join, "JOIN A GAME", Palette.Cream, Palette.Ink, StageTone, PaintJoinArt, () => Pick(State.JoinList), 1);
            ErrorLine(body, 8 + 2 * cardH + 2 * gap);
        }

        /// <summary>A big card like Home's tiles: the picture in a tone window, the title, a play disc.</summary>
        void ChoiceCard(RectTransform at, string label, Color face, Color ink, Color tone, Action<Painter, Rect, Color> art, Action click, int index)
        {
            var b = UI.Button(at, null, face, 0, 42, 12, "Card");
            var window = UI.Rect("Window", b.Content);
            window.anchorMin = new Vector2(0, 0);
            window.anchorMax = new Vector2(0, 1);
            window.pivot = new Vector2(0, 0.5f);
            window.offsetMin = new Vector2(14, 14);
            window.offsetMax = new Vector2(14 + 250, -14);
            UI.Shape(window, (p, r) =>
            {
                p.RoundedRect(r, 32, tone);
                art(p, r, ink);
            }, "Art");

            var t = UI.Text(b.Content, label, 50, ink, face == Palette.Cream ? TextLook.Plain : TextLook.Outline, "Title");
            t.alignment = TextAlignmentOptions.Left;
            t.rectTransform.Stretch(290, 0, 30, 0);
            t.enableAutoSizing = true;
            t.fontSizeMin = 30;
            t.fontSizeMax = 50;

            var disc = UI.Rect("Play", b.Content);
            disc.anchorMin = disc.anchorMax = disc.pivot = new Vector2(1, 0);
            disc.sizeDelta = new Vector2(56, 56);
            disc.anchoredPosition = new Vector2(-22, 22);
            UI.Shape(disc, (p, r) =>
            {
                float s = r.width;
                p.Circle(r.center, s * 0.5f, ink);
                var c = r.center + new Vector2(s * 0.04f, 0);
                p.Polygon(new[] { c + new Vector2(-s * 0.13f, s * 0.17f), c + new Vector2(s * 0.19f, 0), c + new Vector2(-s * 0.13f, -s * 0.17f) }, face);
            }, "Disc");

            b.Clicked += () => click();
            PopIn(at, 0.06f + index * 0.06f);
        }

        /// <summary>A phone sending its game out: the phone with Wi-Fi arcs over it.</summary>
        static void PaintHostArt(Painter p, Rect r, Color ink)
        {
            float u = Mathf.Min(r.width, r.height);
            var c = r.center;
            var phone = new Rect(c.x - u * 0.17f, c.y - u * 0.36f, u * 0.34f, u * 0.5f);
            p.RoundedRect(phone, u * 0.06f, ink);
            p.RoundedRect(new Rect(phone.x + u * 0.035f, phone.y + u * 0.06f, phone.width - u * 0.07f, phone.height - u * 0.11f), u * 0.03f, DockTone);
            Glyphs.SeatDot(p, phone.center + new Vector2(0, u * 0.01f), u * 0.045f, PlayerStyle.Color(0));
            Glyphs.Wifi(p, new Rect(c.x - u * 0.25f, c.y + u * 0.08f, u * 0.5f, u * 0.4f), ink);
        }

        /// <summary>Joining: Wi-Fi arcs over a row of the four seats.</summary>
        static void PaintJoinArt(Painter p, Rect r, Color ink)
        {
            float u = Mathf.Min(r.width, r.height);
            var c = r.center;
            Glyphs.Wifi(p, new Rect(c.x - u * 0.3f, c.y - u * 0.08f, u * 0.6f, u * 0.5f), ink);
            for (int i = 0; i < 4; i++)
                Glyphs.SeatDot(p, new Vector2(c.x + (i - 1.5f) * u * 0.18f, c.y - u * 0.27f), u * 0.055f, PlayerStyle.Color(i));
        }

        // ── Name ─────────────────────────────────────────────────────────────────────

        void BuildName()
        {
            var label = UI.Text(body, "Your name", 34, Palette.Muted, TextLook.Plain, "Label");
            Band(label.rectTransform, 40, 48);

            var fieldRT = Band(body, "Field", 104, 136, 20, 20);
            var box = UI.Chunky(fieldRT, Palette.Cream, 48, 10, "Box");
            box.raycastTarget = true;
            box.gameObject.SetActive(false);   // configure the field before it wakes
            var area = UI.Rect("TextArea", box.transform).Stretch(36, 16, 36, 8);
            area.gameObject.AddComponent<RectMask2D>();
            var text = UI.Text(area, "", 60, Palette.Ink, TextLook.Plain, "Text");
            nameField = box.gameObject.AddComponent<TMP_InputField>();
            nameField.textViewport = area;
            nameField.textComponent = text;
            nameField.fontAsset = Fonts.Main;
            nameField.pointSize = 60;
            nameField.characterLimit = NetNames.MaxChars;
            nameField.lineType = TMP_InputField.LineType.SingleLine;
            nameField.richText = false;
            nameField.customCaretColor = true;
            nameField.caretColor = Palette.Ink;
            nameField.caretWidth = 4;
            nameField.selectionColor = Palette.A(Palette.Gold, 0.45f);
            nameField.text = session.HasName ? session.MyName : "";
            nameField.transition = Selectable.Transition.None;
            nameField.onSubmit.AddListener(_ => ConfirmName());
            box.gameObject.SetActive(true);
            PopIn(fieldRT, 0.04f);

            var ok = Band(body, "Ok", 290, 124);
            ok.anchorMin = ok.anchorMax = new Vector2(0.5f, 1);
            ok.sizeDelta = new Vector2(300, 124);
            var b = UI.Button(ok, null, Green, 0, 62, 10, "Button");
            UI.Shape(b.Content, (p, r) => Glyphs.Tick(p, r, Palette.Cream), "Tick");
            b.Clicked += ConfirmName;
            PopIn(ok, 0.1f);

            StartCoroutine(Ease.Delay(0.05f, () => { if (nameField != null) nameField.ActivateInputField(); }));
        }

        void ConfirmName()
        {
            if (nameField == null) return;
            string n = nameField.text.Trim();
            if (n.Length == 0) { Shaker.Shake((RectTransform)nameField.transform, 12f); return; }
            if (renaming)
            {
                renaming = false;
                session.Rename(n);
                Go(LobbyState());
                return;
            }
            session.MyName = n;
            Enter(afterName);
        }

        void Rename()
        {
            renaming = true;
            Go(State.Name);
        }

        // ── Lobby (host) and waiting (joiner) ────────────────────────────────────────

        void BuildHostLobby()
        {
            // The big code, and the name the game shows up under on other phones.
            var card = Band(body, "Code", 0, 232);
            UI.Chunky(card, Palette.Cream, 48, 0, "Box");
            var label = UI.Text(card, "Join code", 30, Palette.Muted, TextLook.Plain, "Label");
            Band(label.rectTransform, 20, 40);
            var code = hostCode = UI.Text(card, "", 128, Palette.Ink, TextLook.Plain, "Code");
            Band(code.rectTransform, 56, 124);
            code.enableAutoSizing = true;
            ShowHostCode();
            var name = UI.Text(card, NetNames.ServiceName(session.MyName), 30, Palette.Muted, TextLook.Plain, "GameName");
            Band(name.rectTransform, 178, 40);
            PopIn(card, 0.04f);

            seatsArea = Band(body, "Seats", 256, 216);
            controlsArea = Band(body, "Controls", 496, 72);

            // Difficulty: the level word in its colour over the intro's slider.
            int level = session.HostLobby != null ? session.HostLobby.Difficulty : 1;
            levelWord = UI.Text(body, GameIntro.Levels[level], 60, GameIntro.LevelColor(level), TextLook.Plain, "Level");
            Band(levelWord.rectTransform, 588, 70);
            var sRT = Band(body, "Slider", 662, 84);
            sRT.anchorMin = sRT.anchorMax = new Vector2(0.5f, 1);
            sRT.sizeDelta = new Vector2(420, 84);
            slider = sRT.gameObject.AddComponent<LevelSlider>();
            slider.Build(level, GameIntro.LevelColor);
            slider.Changed += SetLevel;

            var startRT = UI.Rect("Start", body);
            startRT.anchorMin = startRT.anchorMax = startRT.pivot = new Vector2(0.5f, 0);
            startRT.sizeDelta = new Vector2(360, 124);
            startRT.anchoredPosition = new Vector2(0, 30);
            var start = UI.Button(startRT, "START", Green, 64, 62, 10, "Button");
            startBox = start.Box;
            start.Clicked += () =>
            {
                if (session.HostLobby == null || !session.HostLobby.CanStart) { Shaker.Shake((RectTransform)start.transform, 10f); return; }
                Haptics.Play(Haptics.Kind.Medium);
                session.StartRound(Info, session.HostLobby.Difficulty);
            };
            PopIn(startRT, 0.16f);

            // Nobody arriving? Usually Local Network permission (or a different Wi-Fi).
            permissionHint = UI.Text(body, $"Friends can't join? {LocalNetworkTip}, and be on the same Wi-Fi.", 28, Palette.Muted, TextLook.Plain, "Hint");
            permissionHint.textWrappingMode = TextWrappingModes.Normal;
            Band(permissionHint.rectTransform, 754, 80, 20, 20);
            permissionHint.gameObject.SetActive(false);
            RefreshLobby();
        }

        /// <summary>The big code, or "Connect to Wi-Fi" when this phone has no Wi-Fi to give a code for.</summary>
        void ShowHostCode()
        {
            if (hostCode == null) return;
            bool none = session.NoWifi || string.IsNullOrEmpty(session.Code);
            hostCode.text = none ? "Connect to Wi-Fi" : session.Code;
            hostCode.color = none ? Palette.Bad : Palette.Ink;
            hostCode.fontSizeMin = none ? 30 : 60;
            hostCode.fontSizeMax = none ? 64 : 128;
        }

        void SetLevel(int level)
        {
            session.SetDifficulty(level);
            PlayerPrefs.SetInt($"pm.diff.{Info.Id}", level);
            slider.SetLevel(level, animate: true);
            levelWord.text = GameIntro.Levels[level];
            levelWord.color = GameIntro.LevelColor(level);
            Spring.Pop(levelWord.transform, 4f);
        }

        void BuildWaiting()
        {
            var icon = Band(body, "Icon", 10, 300);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 1);
            icon.sizeDelta = new Vector2(346, 300);
            UI.Shape(icon, Info.PaintIcon, "IconShape");
            Bob.On(icon, 8f, 2f, 0f, 3f);

            var line = waitingLine = UI.Text(body, WaitingText(), 42, Palette.Ink, TextLook.Plain, "Waiting");
            Band(line.rectTransform, 340, 60);
            line.enableAutoSizing = true;
            line.fontSizeMin = 28;
            line.fontSizeMax = 42;
            busyLabel = line;

            seatsArea = Band(body, "Seats", 430, 216);
            RefreshLobby();
        }

        TextMeshProUGUI waitingLine;

        string WaitingText()
        {
            string host = session.HostName;
            return $"Waiting for {(string.IsNullOrEmpty(host) ? "the host" : host)} to start…";
        }

        /// <summary>Redraws the seat chips (and the host's controls) from the session's lobby, never from old indices.</summary>
        void RefreshLobby()
        {
            if (seatsArea == null || !session.TryGetLobby(out var lobby) || lobby.Seats == null) return;
            if (waitingLine != null) waitingLine.text = WaitingText();   // the host may have renamed
            ShowHostCode();   // the Wi-Fi may have come, gone or changed
            bool isHost = session.Current == WifiSession.Role.Host;
            bool inRound = isHost && session.HostLobby.InRound;
            for (int c = seatsArea.childCount - 1; c >= 0; c--) Destroy(seatsArea.GetChild(c).gameObject);
            for (int i = 0; i < HostLobby.MaxSeats; i++)
            {
                var cell = UI.Rect($"Seat{i}", seatsArea);
                int col = i % 2, row = i / 2;
                cell.anchorMin = new Vector2(col * 0.5f, 1 - (row + 1) * 0.5f);
                cell.anchorMax = new Vector2((col + 1) * 0.5f, 1 - row * 0.5f);
                cell.offsetMin = new Vector2(col == 0 ? 0 : 8, row == 0 ? 8 : 0);
                cell.offsetMax = new Vector2(col == 0 ? -8 : 0, row == 0 ? 0 : -8);
                SeatChip(cell, i, i < lobby.Seats.Length ? lobby.Seats[i] : default, isHost, inRound);
            }

            if (isHost && controlsArea != null)
            {
                for (int c = controlsArea.childCount - 1; c >= 0; c--) Destroy(controlsArea.GetChild(c).gameObject);
                var hl = session.HostLobby;
                if (hl.Taken < HostLobby.MaxSeats && !inRound)
                {
                    var add = UI.Rect("AddBot", controlsArea);
                    add.anchorMin = add.anchorMax = new Vector2(0.5f, 0.5f);
                    add.sizeDelta = new Vector2(220, 72);
                    var b = UI.Button(add, "+ BOT", Palette.Ink, 34, 36, 6, "Button");
                    b.Clicked += session.AddBot;
                }
                else if (hl.Taken == HostLobby.MaxSeats && Info.TeamChip != null)
                {
                    var t = UI.Rect("Teams", controlsArea);
                    t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
                    t.sizeDelta = new Vector2(300, 64);
                    var b = UI.Button(t, null, Palette.Cream, 0, 32, 0, "Button");
                    var lab = UI.Text(b.Content, hl.Teams ? Info.TeamChip : Info.Chip, 30, Palette.Ink, TextLook.Plain, "Label");
                    lab.rectTransform.offsetMax = new Vector2(-30, 0);
                    UI.Shape(b.Content, PaintCaret, "Caret");
                    b.Clicked += () =>
                    {
                        bool on = !session.HostLobby.Teams;
                        if (AppRoot.Instance != null) AppRoot.Instance.Teams = on;
                        session.SetTeams(on);
                        Haptics.Play(Haptics.Kind.Light);
                    };
                }
            }

            if (startBox != null && isHost)
                startBox.SetFill(session.HostLobby.CanStart ? Green : Off);
        }

        /// <summary>
        /// One seat: its colour, the name (or BOT) and a Kid/Pro pill. Your own chip has a pencil (tap to rename);
        /// the host gets a small × on the others to send a joiner or a bot away. An empty seat is a soft slot.
        /// </summary>
        void SeatChip(RectTransform cell, int i, SeatInfo seat, bool isHost, bool inRound)
        {
            var colour = PlayerStyle.Color(i);
            if (seat.State == HostLobby.Empty)
            {
                UI.Box(cell, StageTone, 30, "Slot");
                UI.Shape(cell, (p, r) => p.Circle(new Vector2(r.xMin + 40, r.center.y), 13, Palette.A(colour, 0.45f)), "Dot");
                return;
            }

            bool mine = i == session.MySeat;
            bool human = seat.State == HostLobby.Human;
            var b = UI.Button(cell, null, colour, 0, 30, 8, "Chip");
            string label = human ? seat.Name : seat.State == HostLobby.Bot ? "BOT" : seat.Name;
            float rightPad = human ? 112 : 24;
            var name = UI.Text(b.Content, label, 38, Palette.Cream, TextLook.Outline, "Name");
            name.alignment = TextAlignmentOptions.Left;
            name.rectTransform.Stretch(24, 0, rightPad + (mine ? 40 : 0), 0);
            name.enableAutoSizing = true;
            name.fontSizeMin = 22;
            name.fontSizeMax = 38;
            if (seat.State == HostLobby.Dropped) name.alpha = 0.6f;

            if (mine)
            {
                name.ForceMeshUpdate();
                float w = Mathf.Min(name.preferredWidth, cell.rect.width - 24 - rightPad - 40);
                var pen = UI.Shape(b.Content, (p, r) => Glyphs.Pencil(p, r, Palette.A(Palette.Cream, 0.9f)), "Pencil");
                pen.rectTransform.anchorMin = pen.rectTransform.anchorMax = new Vector2(0, 0.5f);
                pen.rectTransform.sizeDelta = new Vector2(30, 30);
                pen.rectTransform.anchoredPosition = new Vector2(24 + w + 22, 0);
                b.Clicked += Rename;
            }

            if (human)
            {
                int lvl = Mathf.Clamp(seat.Level, SeatLevels.Normal, SeatLevels.Pro);
                var pillRT = UI.Rect("Level", b.Content);
                pillRT.anchorMin = pillRT.anchorMax = pillRT.pivot = new Vector2(1, 0.5f);
                pillRT.sizeDelta = new Vector2(92, 46);
                pillRT.anchoredPosition = new Vector2(-14, 0);
                bool canSet = mine || isHost;
                var pill = UI.Button(pillRT, null, Palette.Cream, 0, 23, 0, "Button");
                if (lvl == SeatLevels.Normal) UI.Shape(pill.Content, PaintCaretMid, "Caret");
                else UI.Text(pill.Content, SeatLevels.Tag(lvl), 26, Palette.Ink, TextLook.Plain, "Tag");
                if (canSet)
                    pill.Clicked += () =>
                    {
                        byte next = (byte)(lvl == SeatLevels.Normal ? SeatLevels.Kid : lvl == SeatLevels.Kid ? SeatLevels.Pro : SeatLevels.Normal);
                        if (mine) session.SetMyLevel(next);
                        else session.SetSeatLevel(i, next);
                        Haptics.Play(Haptics.Kind.Light);
                    };
                else pill.enabled = false;
            }

            if (isHost && i > 0 && !inRound)
            {
                var x = UI.Rect("Remove", cell);
                x.anchorMin = x.anchorMax = x.pivot = new Vector2(1, 1);
                x.sizeDelta = new Vector2(46, 46);
                x.anchoredPosition = new Vector2(10, 12);
                var xb = UI.Button(x, null, Palette.Cream, 0, 23, 4, "Button");
                UI.Shape(xb.Content, (p, r) => Glyphs.Cross(p, r, Palette.Ink), "Cross");
                int seatNo = i;
                xb.Clicked += () => session.RemoveSeat(seatNo);
            }
        }

        static void PaintCaret(Painter p, Rect r)
        {
            var c = new Vector2(r.xMax - 30, r.center.y);
            p.Polygon(new[] { c + new Vector2(-8, 6), c + new Vector2(8, 6), c + new Vector2(0, -6) }, Palette.Muted);
        }

        static void PaintCaretMid(Painter p, Rect r)
        {
            var c = r.center;
            p.Polygon(new[] { c + new Vector2(-9, 6), c + new Vector2(9, 6), c + new Vector2(0, -7) }, Palette.Muted);
        }

        // ── Join list ────────────────────────────────────────────────────────────────

        void BuildJoinList()
        {
            via = Via.List;
            session.StartBrowse();
            float top = ErrorLine(body, 0) ? 64 : 0;
            listArea = Band(body, "Games", top + 8, 5 * 128);

            searching = UI.Shape(body, (p, r) => Glyphs.Wifi(p, r, Palette.Muted), "Searching");
            var sr = searching.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 1);
            sr.pivot = new Vector2(0.5f, 1);
            sr.sizeDelta = new Vector2(180, 180);
            sr.anchoredPosition = new Vector2(0, -(top + 120));

            permissionHint = UI.Text(body, $"Can't see any games? {LocalNetworkTip}, or enter the code.", 32, Palette.Muted, TextLook.Plain, "Hint");
            permissionHint.textWrappingMode = TextWrappingModes.Normal;
            Band(permissionHint.rectTransform, top + 330, 130, 30, 30);
            permissionHint.gameObject.SetActive(false);

            var codeRT = UI.Rect("EnterCode", body);
            codeRT.anchorMin = codeRT.anchorMax = codeRT.pivot = new Vector2(0.5f, 0);
            codeRT.sizeDelta = new Vector2(400, 104);
            codeRT.anchoredPosition = new Vector2(0, 40);
            var b = UI.Button(codeRT, null, Palette.Cream, 0, 52, 8, "Button");
            UI.Text(b.Content, "Enter code", 40, Palette.Ink, TextLook.Plain, "Label");
            b.Clicked += () => { if (busy) StopJoining(); error = null; Go(State.CodePad); };
            PopIn(codeRT, 0.1f);
            nextPoll = 0;
            UpdateList();
        }

        void UpdateList()
        {
            if (listArea == null) return;
            if (Time.unscaledTime >= nextPoll)
            {
                nextPoll = Time.unscaledTime + 0.5f;
                var found = session.Found;
                var sb = new System.Text.StringBuilder(busy ? "busy|" : "|");
                foreach (var g in found) sb.Append(g.Name).Append('·').Append(g.Players).Append('|');
                string sig = sb.ToString();
                if (sig != shownGames)
                {
                    shownGames = sig;
                    rows.Clear();
                    rows.AddRange(found);
                    BuildRows();
                }
            }
            bool none = rows.Count == 0;
            if (searching != null)
            {
                searching.gameObject.SetActive(none);
                searching.color = new Color(1, 1, 1, 0.35f + 0.3f * Mathf.Cos(Time.unscaledTime * 3f));
            }
            if (permissionHint != null) permissionHint.gameObject.SetActive(none && Time.unscaledTime - enteredAt >= HintAfter);
        }

        void BuildRows()
        {
            bool firstBuild = listArea.childCount == 0;
            for (int c = listArea.childCount - 1; c >= 0; c--) Destroy(listArea.GetChild(c).gameObject);
            busyLabel = null;
            for (int k = 0; k < rows.Count && k < 5; k++)
            {
                var g = rows[k];
                var rt = Band(listArea, $"Game{k}", k * 128, 112);
                var b = UI.Button(rt, null, Palette.Cream, 0, 40, 8, "Button");
                UI.Shape(b.Content, (p, r) =>
                {
                    var c = new Vector2(r.xMin + 54, r.center.y);
                    p.Circle(c, 38, Palette.Paper);
                    Glyphs.Wifi(p, new Rect(c.x - 30, c.y - 30, 60, 60), Palette.Ink);
                    var d = new Vector2(r.xMax - 50, r.center.y);
                    p.Circle(d, 30, Green);
                    var t = d + new Vector2(2, 0);
                    p.Polygon(new[] { t + new Vector2(-8, 10), t + new Vector2(12, 0), t + new Vector2(-8, -10) }, Palette.Cream);
                }, "Marks");
                string text = $"{g.Name} · {g.Players} {(g.Players == 1 ? "player" : "players")}";
                var t2 = UI.Text(b.Content, text, 36, Palette.Ink, TextLook.Plain, "Label");
                t2.alignment = TextAlignmentOptions.Left;
                t2.rectTransform.Stretch(110, 0, 100, 0);
                t2.enableAutoSizing = true;
                t2.fontSizeMin = 22;
                t2.fontSizeMax = 36;
                if (busy && joining == g.Name) busyLabel = t2;
                var game = g;
                b.Clicked += () =>
                {
                    if (busy) return;
                    error = null;
                    busy = true;
                    joining = game.Name;
                    shownGames = null;   // redraw with this row busy
                    session.Join(game);
                };
                if (firstBuild) PopIn(rt, 0.04f * k);
            }
        }

        string joining;
        RectTransform errorRT;

        // ── Code pad ─────────────────────────────────────────────────────────────────

        void BuildCodePad()
        {
            via = Via.Code;
            var label = UI.Text(body, "Enter code", 34, Palette.Muted, TextLook.Plain, "Label");
            Band(label.rectTransform, 0, 46);

            var display = Band(body, "Display", 52, 150, 20, 20);
            UI.Chunky(display, Palette.Cream, 48, 0, "Box");
            codeText = UI.Text(display, "", 100, Palette.Ink, TextLook.Plain, "Code");
            codeText.richText = true;
            codeText.enableAutoSizing = true;
            codeText.fontSizeMin = 48;
            codeText.fontSizeMax = 100;
            codeText.rectTransform.Stretch(30, 0, 30, 0);
            PopIn(display, 0.03f);

            if (ErrorLine(body, 212) && error == WifiSession.Friendly(JoinerSession.NoConnect))
            {
                // Couldn't reach it: most often Local Network permission, or a different Wi-Fi.
                var hint = UI.Text(body, $"{LocalNetworkTip}, and be on the same Wi-Fi as the host.", 28, Palette.Muted, TextLook.Plain, "Hint");
                hint.textWrappingMode = TextWrappingModes.Normal;
                Band(hint.rectTransform, 322 + 4 * 96 + 3 * 12 + 14, 80, 30, 30);
            }

            // "Enter full address": the dash key types dots instead, for a whole address.
            var toggle = UI.Text(body, "Enter full address", 28, fullMode ? Palette.Ink : Palette.Muted, TextLook.Plain, "FullAddress");
            Band(toggle.rectTransform, 266, 44);
            toggle.raycastTarget = true;
            var tp = toggle.gameObject.AddComponent<Pressable>();
            tp.Clicked += () => { fullMode = !fullMode; error = null; Go(State.CodePad); };
            if (fullMode)
            {
                var tick = UI.Shape(toggle.transform, (p, r) => Glyphs.Tick(p, r, Palette.Ink), "Tick");
                float tw = toggle.GetPreferredValues("Enter full address").x;
                tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                tick.rectTransform.sizeDelta = new Vector2(36, 36);
                tick.rectTransform.anchoredPosition = new Vector2(tw / 2 + 26, 0);
            }

            const float keyH = 96, gap = 12;
            var pad = Band(body, "Pad", 322, 4 * keyH + 3 * gap, 40, 40);
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", fullMode ? "." : "-", "0", "<" };
            for (int k = 0; k < keys.Length; k++)
            {
                int col = k % 3, row = k / 3;
                var cell = UI.Rect($"Key{keys[k]}", pad);
                cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0, 1);
                cell.anchorMin = new Vector2(col / 3f, 1);
                cell.anchorMax = new Vector2((col + 1) / 3f, 1);
                cell.offsetMin = new Vector2(col == 0 ? 0 : gap / 2, -(row * (keyH + gap) + keyH));
                cell.offsetMax = new Vector2(col == 2 ? 0 : -gap / 2, -row * (keyH + gap));
                var b = UI.Button(cell, null, Palette.Cream, 0, 34, 8, "Button");
                string key = keys[k];
                if (key == "<") UI.Shape(b.Content, (p, r) => Glyphs.Backspace(p, new Rect(r.center.x - 34, r.center.y - 34, 68, 68), Palette.Ink, Palette.Cream), "Glyph");
                else UI.Text(b.Content, key, 54, Palette.Ink, TextLook.Plain, "Digit");
                b.Clicked += () => Type(key);
                PopIn(cell, 0.06f + 0.015f * k);
            }

            var connectRT = UI.Rect("Connect", body);
            connectRT.anchorMin = connectRT.anchorMax = connectRT.pivot = new Vector2(0.5f, 0);
            connectRT.sizeDelta = new Vector2(400, 124);
            connectRT.anchoredPosition = new Vector2(0, 30);
            var connect = UI.Button(connectRT, "CONNECT", Green, 56, 62, 10, "Button");
            startBox = connect.Box;
            var connectLabel = connect.Content.GetComponentInChildren<TextMeshProUGUI>();
            if (busy) busyLabel = connectLabel;
            connect.Clicked += () =>
            {
                if (busy) return;
                if (!CodeReady) { Shaker.Shake((RectTransform)connect.transform, 10f); return; }
                error = null;
                if (errorRT != null) Destroy(errorRT.gameObject);
                busy = true;
                busyLabel = connectLabel;
                session.JoinCode(Typed);   // a problem comes back through ShowProblem
            };
            PopIn(connectRT, 0.2f);
            ShowCode();
        }

        string Typed => fullMode ? full : left + "-" + right;

        bool CodeReady
        {
            get
            {
                if (fullMode) return full.Split('.').Length == 4 && JoinCode.TryResolve(full, null, out _);
                return left.Length > 0 && right.Length > 0 && int.Parse(left) <= 255 && int.Parse(right) <= 255;
            }
        }

        void Type(string key)
        {
            if (busy) return;
            if (error != null) { error = null; if (errorRT != null) Destroy(errorRT.gameObject); }
            if (key == "<")
            {
                if (fullMode) { if (full.Length > 0) full = full.Substring(0, full.Length - 1); }
                else if (right.Length > 0) right = right.Substring(0, right.Length - 1);
                else if (left.Length > 0) left = left.Substring(0, left.Length - 1);
                if (!fullMode && right.Length == 0) dashTyped = false;   // back on the left of the dash
            }
            else if (fullMode)
            {
                bool dot = key == ".";
                int dots = full.Split('.').Length - 1;
                if (full.Length < 15 && (!dot || (full.Length > 0 && !full.EndsWith(".") && dots < 3))) full += key;
            }
            else if (key == "-") { if (left.Length > 0) dashTyped = true; }
            else if (!dashTyped && left.Length < 3) { left += key; if (left.Length == 3) dashTyped = true; }
            else if (right.Length < 3) { dashTyped = true; right += key; }
            if (!fullMode && left.Length == 0) dashTyped = false;
            ShowCode();
        }

        bool dashTyped;

        void ShowCode()
        {
            if (codeText == null) return;
            string muted = "#" + ColorUtility.ToHtmlStringRGB(Off);
            if (fullMode)
                codeText.text = full.Length == 0 ? $"<color={muted}>192.168.47.12</color>" : full;
            else if (left.Length == 0 && right.Length == 0)
                codeText.text = $"<color={muted}>47-12</color>";
            else
                codeText.text = $"{left}<color=#{ColorUtility.ToHtmlStringRGB(Palette.Muted)}>-</color>{right}";
            if (startBox != null) startBox.SetFill(CodeReady || busy ? Green : Off);
        }

        // ── Shared bits ──────────────────────────────────────────────────────────────

        /// <summary>The error, in the Bad red, at <paramref name="top"/>. Returns whether there was one.</summary>
        bool ErrorLine(RectTransform parent, float top)
        {
            if (string.IsNullOrEmpty(error)) return false;
            var rt = errorRT = Band(parent, "Error", top, 56);
            var t = UI.Text(rt, error, 32, Palette.Bad, TextLook.Plain, "Text");
            t.textWrappingMode = TextWrappingModes.Normal;
            t.enableAutoSizing = true;
            t.fontSizeMin = 22;
            t.fontSizeMax = 32;
            Shaker.Shake(t.rectTransform, 10f);   // the stretched text, so the band keeps its place
            return true;
        }

        /// <summary>A new child across <paramref name="parent"/>, <paramref name="h"/> tall, <paramref name="top"/> from its top.</summary>
        static RectTransform Band(RectTransform parent, string name, float top, float h, float leftInset = 0, float rightInset = 0)
        {
            var rt = UI.Rect(name, parent);
            Band(rt, top, h, leftInset, rightInset);
            return rt;
        }

        static void Band(RectTransform rt, float top, float h, float leftInset = 0, float rightInset = 0)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(leftInset, -top - h); rt.offsetMax = new Vector2(-rightInset, -top);
        }

        /// <summary>New elements arrive with a small OutBack pop, staggered.</summary>
        void PopIn(RectTransform rt, float delay)
        {
            rt.localScale = Vector3.zero;
            StartCoroutine(PopRoutine(rt, delay));
        }

        static IEnumerator PopRoutine(RectTransform rt, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            yield return Ease.Tween(0.3f, k => { if (rt != null) rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k); }, Ease.OutBack);
        }
    }
}
