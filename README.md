# CCUI

**Run many Claude Code sessions side by side, in a native Windows app that knows what each one is doing.**

CCUI is a WPF desktop app. Every session is a real `claude` process in its own terminal pane, drawn by CCUI
itself with transparency, a background image, colour emoji and Windows Terminal colour schemes. Around the
terminals, CCUI reads the session transcripts and shows what is going on: which sessions are working, waiting
for you or running subagents, how much context each one has used, and every prompt, response and tool call in a
detail view. Sessions live in folders of your own, settings change live from a settings page, plugins can add
their own panels and follow every session, and it updates itself from GitHub releases. Close it and open it again
later and everything is back: the sessions, the pane layout and the window.

![Four Claude Code sessions tiled in CCUI: the folder tree and the Globe plugin on the left, per-session stats and activity meters in each pane header, the animated mesh behind the terminals](docs/images/screenshot.png)

*Demo mode, so no tokens were spent on this picture. The globe is a plugin, the landscape behind the panes is the
optional animated mesh.*

## Why native

- **WPF, not a browser in a frame.** No bundled Chromium, no web renderer per pane. A dozen sessions run in one
  process with the memory and startup time of a normal desktop app, and the terminals stay sharp at any DPI.
- **A terminal built for this job.** Terminal emulation and rendering are CCUI's own, so panes compose with
  acrylic, Mica, background images and overlays, which a hosted native terminal control cannot do. Emoji are
  rasterised in colour with Direct2D; box drawing and block characters are drawn as geometry so Claude Code's
  borders and bars join seamlessly.
- **The current ConPTY, bundled.** CCUI ships Microsoft's latest pseudo console and asks it to measure text by
  grapheme cluster, the way Claude Code lays out its UI. On a machine without the bundled files it falls back to
  the one built into Windows.
- **State from data, not screen scraping.** Claude Code writes every session to a JSONL transcript. CCUI tails
  it, and registers a few hooks, so session state, stats and timeline are exact rather than guessed.

## Features

### Sessions, side by side

- **Panes, Visual Studio style.** Dock, tab, split, float and re-dock sessions (AvalonDock). `Ctrl+Shift+G`
  tiles everything into a grid.
- **Live state everywhere.** Each pane, tab and list entry shows working, waiting for you, needs attention
  (permission prompts and questions), or exited. A spinner marks the sessions that are busy.
- **Subagents.** Running subagents appear under their session in the list and drive the activity meters.
- **Session list.** Every recent session on the machine, newest first and filterable; open or resume any of them.
  Sessions killed by a reboot are flagged with a one-click "Reopen".
- **Folders.** Arrange sessions in a tree of folders of your own: right-click to start a session in a folder, add
  subfolders, rename, pin sessions to the top, and drag sessions and folders around. A folder can have a working
  directory, which new sessions start in and which gathers unplaced sessions from under it, and a vault folder (an
  Obsidian vault, or a folder inside one) that applies to everything below it and opens in Obsidian with one click.
  The tree is saved in `%LOCALAPPDATA%\CCUI\folders.json`.
- **Follows Claude Code.** `/clear` and `/compact` are understood, `/rename` titles show up, a cancelled turn
  reads as cancelled, and sessions are always resumed by full session id.

### Insight into each session

- **Header stats.** Model, turn time and total time, tokens in, out and from cache, context window used, tool
  calls and failed tool calls.
- **Activity meters.** Two VU-style meters per session show traffic to and from the model as it happens.
- **Detail view.** Every prompt, response, thinking block, tool call with its input and result, and system
  message, by time or filtered by kind. Failed tool calls have their own tab.
- **Attention.** When Claude asks something in a pane you are not looking at, the pane and the list say so.

### Looks the way you want

- **Transparency and backdrops.** Acrylic, Mica or Mica Alt behind the whole window (Windows 11), a tint over
  it, and per-terminal opacity.
- **Background images.** Any image behind the terminals, with opacity, stretch and alignment settings.
- **An animated mesh.** Optionally, a dotted landscape in perspective behind the whole window, lifted by a slow
  swell with translucent coloured faces. Strength, speed (down to barely moving), colours and detail are settings.
- **Windows Terminal colour schemes.** Built-in schemes, or paste your own from Windows Terminal's
  `settings.json`; the format is the same.
- **Fonts and cursor.** Font family, size, weight, fallback fonts, line height, cursor shape and blink, bold
  rendering, built-in glyphs for box drawing, and colour emoji on or off.
- **Accent and focus.** An accent colour for the active tab and a coloured border on the focused pane.
- **A settings page.** `Ctrl+,` opens it. Fonts, colours, backdrop, opacity, the mesh and key bindings change in
  every open pane as soon as you save; Claude Code options apply to the next session. It writes only what you
  changed to a personal file that survives updates.

### Extend it

- **Plugins.** A plugin is a DLL in `%LOCALAPPDATA%\CCUI\plugins\<Name>\` (or shipped next to the exe) that
  implements one small interface. It can add its own panels above or below the session list and follow every
  session: opened, changed and closed, and every prompt, response, thinking block, tool call and result as it
  lands in the transcript. The contract is one assembly with no other dependency on CCUI; see
  [docs/plugins.md](docs/plugins.md).
- **The Globe.** The plugin that ships with CCUI: a globe lit for day and night as of now, a marker per place,
  and each place's local time underneath. Spin it with the mouse, click to pause it, and set your own places in
  the settings file.

### Keyboard first

- `Alt+Arrow` moves focus to the pane in that direction, geometrically, across the main and floating windows.
- `Ctrl+Shift+T` new session, `Ctrl+Shift+W` close, `Ctrl+Shift+D` detail view, `Ctrl+Shift+B` and
  `Ctrl+Shift+E` show and focus the session list, `Ctrl+Shift+G` tile, `Ctrl+,` settings. All rebindable.
- In the terminal: `Ctrl+C` copies a selection and interrupts otherwise, `Ctrl+Shift+C` always copies, `Ctrl+V`
  pastes (bracketed when Claude asks for it), right-click copies or pastes, `Shift+Enter` inserts a newline, and
  `Ctrl+click` opens a URL. Extra chords can be mapped to any text with `SendKeys`.
- Drop files on a terminal, or paste files copied in Explorer, and their paths go to Claude Code, which attaches
  images and references other files. An image on the clipboard pastes through Claude Code's own image paste.

### Save and restore

- Open sessions, the docking layout, the window position and size, and dismissed notices are saved
  automatically and come back on the next start.
- Sessions start from a fresh logon environment, so they behave like Claude Code started from the Start menu,
  wherever CCUI itself was launched from.

### Demo mode

Four scripted sessions that look and behave like Claude Code (colours, box drawing, emoji, spinner, status
line, transcript events), so you can try the whole UI without running Claude or spending tokens.

## Install it

Download `CCUI.App-win-Setup.exe` from the [latest release](https://github.com/TJaenichen/CCUI/releases/latest) and
run it. It installs per user (no admin rights), adds a Start menu entry, and bundles the .NET runtime. Installed
copies check GitHub for new versions a few times a day, download them in the background, and show an
**Update to x.y.z** chip in the title bar; one click restarts CCUI into the new version with the same sessions
open. Updates are deltas, so they are small. Windows SmartScreen may warn on the first install because the
installer is not code-signed; "More info" then "Run anyway" gets past it.

A portable zip is published with every release too, for running without an installer (no automatic updates).
The [releases page](https://github.com/TJaenichen/CCUI/releases) lists every version with the changes since the
one before it.

## Run it from source

Requires Windows 10/11 and the .NET 10 SDK. Visual Studio 2026 is optional.

1. Open `src/CCUI.sln` and set **CCUI.App** as the startup project.
2. Pick a launch profile: **CCUI** (real sessions) or **CCUI (Demo)** (no Claude needed).
3. Run.

From a shell:

```
dotnet run --project src/CCUI.App
dotnet run --project src/CCUI.App -- --Demo:Enabled=true
```

## Configure it

The settings page (`Ctrl+,`, or the gear in the title bar) covers the terminal look, the window, Claude Code's
command line, the session list, key bindings, the workspace, updates and plugins, and saves only what you changed
to `%LOCALAPPDATA%\CCUI\appsettings.user.json`. That file is also yours to edit by hand, with Windows Terminal's
names and units where they apply, and it is read last and survives updates. The defaults are in
`src/CCUI.App/appsettings.json`:

```jsonc
{
  "Terminal": {
    "FontFamily": "Cascadia Mono",
    "FontSize": 11,
    "ColorScheme": "One Half Dark",
    "Opacity": 80,
    "BackgroundImage": "C:\\Pictures\\wallpaper.jpg",
    "BackgroundImageOpacity": 0.25
  },
  "Appearance": { "Backdrop": "Acrylic", "AccentColor": "#D97757" },
  "Claude": { "Arguments": [ "--model", "opus" ] }
}
```

Settings can also come from environment variables (`CCUI_Terminal__FontSize=13`) and the command line
(`--Demo:Enabled=true`). [docs/configuration.md](docs/configuration.md) lists every setting, including how to
start sessions with `--dangerously-skip-permissions` on one machine only.

## Documentation

- [Architecture](docs/architecture.md): projects, data flow and the main decisions.
- [Configuration](docs/configuration.md): every setting, the demo mode and personal overrides.
- [Plugins](docs/plugins.md): the contract, where plugins live, and how to write one.
- [Testing](docs/testing.md): what is tested where, rendered snapshots, CI and a local runner.
- [Roadmap](docs/roadmap.md): what comes next, and the known gaps.

## Status

CCUI is in daily use and under active development; expect rough edges. The transcript format and hooks it
relies on are Claude Code internals rather than a public contract, so a Claude Code update can call for a CCUI
update. Issues and pull requests are welcome.

## License

[MIT](LICENSE).
