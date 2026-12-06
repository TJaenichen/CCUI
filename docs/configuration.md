# Configuration

All settings are in `src/CCUI.App/appsettings.json` (copied next to the exe). Values are read in this order, later
ones winning:

1. `appsettings.json`
2. `appsettings.{Environment}.json`, where the environment comes from `DOTNET_ENVIRONMENT` (the Visual Studio
   launch profiles set `Demo` or `Development`)
3. `%LOCALAPPDATA%\CCUI\appsettings.user.json`: personal overrides that survive updates
4. Environment variables prefixed `CCUI_` (e.g. `CCUI_Terminal__FontSize=13`)
5. Command-line arguments (e.g. `--Demo:Enabled=true`)

## The settings page

The gear in the title bar, or `Ctrl+,`, opens the settings page. It shows every section below with the values in
effect and saves what you change to `appsettings.user.json`: only the values that differ from the shipped defaults
are written, so a later change of a default still reaches you, and anything else in the file is left alone
(comments are not kept). The configuration reloads when the file changes, whether the page or an editor wrote it:

- the terminal look (fonts, scheme, opacity, background image, cursor, padding), the window appearance and the key
  bindings apply right away, to every open pane;
- Claude Code settings apply to sessions started afterwards;
- session list, workspace and update settings apply after a restart.

Custom colour schemes and `SendKeys` chords are edited in the file; **Open file** on the page gets you there.

## Demo mode

Pick the **CCUI (Demo)** launch profile in Visual Studio, or pass `--Demo:Enabled=true`. Four scripted sessions
open and tile; they print Claude-like output (colours, box drawing, emoji, spinner, status line) and publish
matching transcript events, so the session list, stats, meters and detail view all have live data. Typing a
prompt and pressing Enter gets a short reply that echoes it, which is a quick way to check keyboard input
(AltGr characters, emoji, Shift+Enter). `Demo:Speed` speeds playback up; the script is in
`src/CCUI.Core/Demo/DemoScript.cs`.

## Skipping permission prompts ("YOLO mode")

To start every session with `--dangerously-skip-permissions`, put it in your personal overrides rather than
`appsettings.json`, so it stays on that machine and never becomes the repo default. Create
`%LOCALAPPDATA%\CCUI\appsettings.user.json` (the folder exists once CCUI has run):

```jsonc
{
  "Claude": {
    "Arguments": [ "--dangerously-skip-permissions" ]
  }
}
```

Restart CCUI. New and resumed sessions then start with the flag; panes already open keep their permissions until
they are resumed. Claude runs every tool call without asking, so use it only where that is acceptable. If
organisation-managed Claude Code settings disable bypass mode, Claude refuses the flag and says so in the session.
To use it for one run only, start CCUI with `--Claude:Arguments:0=--dangerously-skip-permissions`.

## Sections

**Claude**: how sessions start.
- `Command`: `claude` by default, found through PATH (claude.exe, or claude.cmd from npm).
- `Arguments`: extra arguments for every session, e.g. `["--model", "opus"]`.
- `FreshEnvironment`: start from a fresh logon environment rather than CCUI's own.
- `RemoveEnvironmentVariables` / `SetEnvironmentVariables`: applied on top.
- `UseSessionHooks`: registers the hooks that let a pane follow `/clear`, show "working" as soon as a prompt is sent, and see "waiting for you" notifications.
- `PseudoConsole`: `Auto`, `Bundled` or `Inbox`.
- `ContextWindowTokens`: denominator of the context-used percentage (use 1000000 for 1M-context models).

**SessionList**: `MaxAgeDays`, `RefreshSeconds`, `RebootLookBackHours`, and `OpenOnClick` to open a session with a
single click instead of a double click (the click selects it either way).

**Terminal**: the terminal look, with Windows Terminal's names and units.
- `FontFamily`, `FontSize` (points), `FontWeight`, `FallbackFontFamilies`, `LineHeight`.
- `ColorScheme`: a built-in scheme (`Campbell`, `Campbell Powershell`, `One Half Dark`, `Tango Dark`) or one
  from `Schemes`. Scheme objects use Windows Terminal's format, so you can paste yours from its settings.json.
- `Opacity` (0–100): how much of the window backdrop shows through the terminal background.
- `BackgroundImage`, `BackgroundImageOpacity`, `BackgroundImageStretchMode`, `BackgroundImageAlignment`.
- `CursorShape` (Bar, Underline, Block), `CursorBlink`, `IntenseTextStyle` (All, Bold, Bright, None).
- `UseBuiltinGlyphs`, `UseColorEmoji`, `ScrollbackLines`, `CopyOnSelect`, `Padding`.
- `SendKeys`: chords that send text. The default maps Shift+Enter to ESC CR, a newline in Claude Code.

**Appearance**: `Backdrop` (Acrylic, Mica, MicaAlt, None; Windows 11), `WindowTint` (#AARRGGBB over the
backdrop), `AccentColor`, `FocusBorderColor`, `FocusBorderThickness`, `MeterDecayMilliseconds`,
`MeterPeakHoldMilliseconds`, `Animations` (the working spinner and the mesh: `On`, `Off`, or `System` to follow
Windows' "Show animations"; not the default because Remote Desktop sessions report animations as off), and
`FreezeOnRemoteDesktop` (on by default: whatever `Animations` says, nothing animates while CCUI is shown over Remote
Desktop; the session type is checked at start, whenever the window gains or loses focus, and when Windows reports a
session switch, so a session taken over from the console freezes and one taken back resumes).

`Appearance:Mesh` is an optional animated background: a dotted landscape in perspective behind the whole window,
lifted by a slowly wandering swell with translucent coloured faces where it rises. `Enabled` (off by default),
`Strength` (0 to 1), `Speed` (1 is a slow drift already, 0.05 barely moves, 0 freezes it; any positive number
works), `PrimaryColor` and `SecondaryColor` for the faces, `Columns` (grid points across the plane, 8 to 240) and
`FrameRate` (1 to 120). It is drawn once behind everything, so the terminals' `Opacity` decides how much of it shows
through, and it only renders while the window is visible and not minimised.

**KeyBindings**: `FocusLeft/Right/Up/Down` (Alt+Arrows), `ToggleDetail` (Ctrl+Shift+D), `NewSession`
(Ctrl+Shift+T), `CloseSession` (Ctrl+Shift+W), `ToggleSessionList` (Ctrl+Shift+B), `FocusSessionList`
(Ctrl+Shift+E), `TileLayout` (Ctrl+Shift+G), `OpenSettings` (Ctrl+OemComma, that is Ctrl+,). Empty disables a
binding.

**Workspace**: `RestoreOnStartup`, `AutoSaveSeconds`, `Path` (default `%LOCALAPPDATA%\CCUI\workspace.json`),
`LaunchStaggerMilliseconds`.

**Update**: how installed copies find new versions (copies run from Visual Studio or an unpacked folder never
update). `Enabled`; `Source`, a GitHub repository whose Releases hold the packages, or a folder or URL with
Velopack packages (handy for testing a build before publishing it); `CheckHours` between checks, the first one
shortly after start; `Prerelease` to also take GitHub pre-releases. A found version is downloaded in the
background and offered as an "Update to x.y.z" chip in the title bar; clicking it restarts CCUI into the new
version, and the open sessions come back with the workspace.

**Plugins**: `Enabled` (load plugins at start) and `Directories`, folders searched besides
`%LOCALAPPDATA%\CCUI\plugins`. A plugin's own settings live under `PluginSettings:<Name>`. See
[plugins.md](plugins.md).

## Terminal keys

Ctrl+C copies when text is selected and sends ^C otherwise; Ctrl+Shift+C always copies; Ctrl+V pastes (bracketed
when the app asks for it); right-click copies a selection or pastes; Shift+PageUp/PageDown scroll.

Pasting and dropping follow Windows Terminal: text is pasted as typed; files copied in Explorer or dropped on the
terminal are pasted as their paths, space-separated and quoted when they contain spaces, which Claude Code turns
into attachments (`[Image #1]`) or file references; an image alone on the clipboard is passed on as Alt+V, Claude
Code's own image paste on Windows.
