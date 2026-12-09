# Slit for Windows

A Windows version of Slit, written in C# (.NET 9, WPF). It is a separate app
from the Mac one in `Sources/`, built to behave the same way.

Hold **Ctrl** and click a paragraph. Slit dims it and leaves an opening on the
line you are reading.

| Do this | To |
| --- | --- |
| Hold Ctrl | Outline the paragraph a click would choose |
| Ctrl + click | Open a session on that paragraph |
| Move the pointer, or ↓ / ↑ | Move the opening to another line |
| Click the dimmed panel | Go to the next line |
| Esc, Ctrl, or click outside | Close the session |

The icon in the notification area has the settings (dimming, visible lines,
outline, tint) and Quit.

The outline and an open session show up in screen sharing, recordings and
remote-desktop tools like any other window. Slit leaves its own drawing out
of the picture only while it is reading the screen.

## Requirements

- 64-bit Windows 10 version 2004 or later, or Windows 11.
- To run: the .NET 9 Desktop Runtime. To build: the .NET 9 SDK (9.0.200 or later).
- A Windows language with "Optical character recognition" installed
  (Settings → Time & language → Language & region). Text is read on the PC;
  nothing leaves it.

## Build, test, run

From this folder:

```
dotnet build Slit.slnx
dotnet test Slit.slnx
dotnet run --project src/Slit.App
```

## Self-test

```
src\Slit.App\bin\Debug\net9.0-windows10.0.19041.0\Slit.exe --selftest C:\some\folder
```

Opens a page of sample text, runs the real screen capture, text recognition
and overlay on it twice (outline then click, and a click with no pause), and
writes `report.json` plus four pictures of that page to the folder. The exit code is 0 when it passed. It photographs only its own
page and installs no keyboard or mouse hooks, but it must run in a desktop
session: started over SSH it has no screen to read.

## Layout

- `src/Slit.Core`: the logic with no Windows in it (paragraph and line
  layout, reading state, slit geometry, settings). Covered by
  `tests/Slit.Core.Tests`.
- `src/Slit.App`: the Windows app (input hooks, screen capture, text
  recognition, overlay, notification-area icon).

## Not in this version yet

Blur mode, word-by-word reveal, the OpenDyslexic redraw, selecting an area by
dragging, adding a paragraph to an open session, auto-advance and edge
scrolling, the settings window, updates, an installer and code signing.

Slit cannot see clicks or keys sent to a window that runs as administrator
unless Slit runs as administrator too.

Files: settings in `%APPDATA%\Slit\settings.json`, log in
`%LOCALAPPDATA%\Slit\slit.log`.
