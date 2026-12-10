# Huddle Up — new mini-game preview brief (shared by all preview agents)

Huddle Up is a phone party game: 1–4 players on ONE iPhone held flat between them (split-screen zones; the top players' zones are rotated 180° so they read from their side). Also playable over Wi-Fi (each phone shows only its own board). Rounds are 30–60 s. Games must be ORIGINAL in look and naming: do not copy any existing branded game.

## Look (art bible — match exactly)
Look at these real screenshots first (Read the PNGs):
- ~/PlayMatesUnity-design/preview-v2/2_intro.png, 4_play2p.png, 5_play4p.png, 6_results.png, x_react2.png, x_math3.png, x_tap2.png
- ~/PlayMatesUnity-design/wifi/07_host_round.png
Rules: flat solid player-colour zones, tone-on-tone shapes (darker/lighter of the zone colour), NO outlines, white bold rounded type with a soft drop shadow, chunky rounded pills, score pills in darker tone ink (NOT white digits), seat emblems (P1 circle, P2 triangle, P3 square, P4 star).
Player colours: P1 coral #F25F5C, P2 ocean #2D9CDB, P3 leaf #3DBE7A, P4 marigold #F5A623.
Palette: Ink #2D3561, Paper #EAF4FC, Muted #6B7393, Gold #FFC93C, Good #2EE58A, Bad #FF4D5E, Orange #FF8A1F, Pink #FF5EAE, Purple #9B51E0, Teal #14C8C0, sky gradient #5B3CF5→#1FA2FF.
Existing critter art (moles with team-colour hard hats, gold mole, bomb, steel helmet) may be reused in new games where it fits.

## What to make, per game
In /Users/chiranjeevsingh/PlayMatesUnity-design/new-games/<game-id>/ :
1. `spec.md` — ≤ 40 lines: one-line pitch; rules (win condition, scoring, round length); 1-player version; 2/3/4-player version; KID/PRO or difficulty; Wi-Fi notes (what is shared/synced); juice (sounds, haptics, effects); what existing code/art it can reuse; open questions.
2. `preview.html` — a self-contained page (inline SVG + CSS, no external files, no JS libraries) showing 3 phone frames side by side at 390×844 CSS px each with rounded corners: (a) the intro card (title, one-line rules, chip like "FIRST TO 10", big PLAY), (b) a 2-player mid-game frame (bottom zone P1 upright, top zone P2 rotated 180°), (c) a 4-player mid-game frame or the win/results moment. Draw the real game pieces (not placeholder boxes). Use system-ui / "SF Pro Rounded", ui-rounded font stack. Keep each file under ~60 KB.
Then render each preview to a PNG to check it (Chrome is not installed; Quick Look's WebKit works and makes a square image, so lay the 3 phones out in a page about 1290 px wide):
`qlmanage -t -s 1400 -o <dir> <dir>/preview.html >/dev/null 2>&1 && mv <dir>/preview.html.png <dir>/preview.png`. Look at the PNG with Read and fix anything ugly or unreadable. Delete nothing outside your own game folders. The Mac's disk is almost full: no other files, no installs.

Never dispatch subagents. Don't touch ~/PlayMatesUnity (no code yet — previews only).
Return only: the game ids done, and one line per game of anything the user should decide.
