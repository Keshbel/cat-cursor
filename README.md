# Cat Cursor · Windows

[Русский](README.ru.md) · [Original project](https://github.com/brocketdesign/cat-cursor) · [Original downloads](https://github.com/brocketdesign/cat-cursor/releases)

A small animated companion follows your pointer and taps where you click. On Windows it can automatically hide in games and while you work in Unity Editor.

![Six Windows heroes showing lightning, fire, ice, earthquakes, shadows and stardust](docs/windows-heroes.gif)

_Movement trails and click effects rendered by the Windows app. Choose one hero at a time in the tray menu._

**Project credits**
[Didier B. (@brocketdesign)](https://github.com/brocketdesign) created [Cat Cursor](https://github.com/brocketdesign/cat-cursor), including the original Windows app and the macOS superheroes. The original project credits [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899) for the concept. [@Keshbel](https://github.com/Keshbel) maintains this independent Windows fork.

## [Download for Windows 10 and 11](https://github.com/Keshbel/cat-cursor/releases/download/v1.4.0-win.2/Cat-Cursor-Windows.zip)

Extract the ZIP and run `Cat Cursor.exe`. This is an unsigned portable build. If another copy is running, quit it from the tray first.

Click the tray icon and enable **Pause in games and Unity Editor**. If game pause was already on, it now covers the editor automatically.

![Cursor size, opacity, volume and game pause settings](docs/windows-cursor-en.png)

## Windows changes

| Area | Behavior |
| --- | --- |
| Heroes | Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound bring lightning, fire, ice, ground shocks, shadows and stars to Windows. Capes and effects react to motion and clicks. |
| Pointer | Keep the arrow visible, fade the companion at rest and align paw strikes with the actual click, even after a fast move. |
| Controls | The cursor panel opens first. Size ranges from 24% to 150% and opacity from 30% to 100%, with visible percentages. |
| Audio | A tray shortcut opens the mixer. Adjust six effects and six animal voices independently. At 10% master volume, a 50% channel plays at 5%. |
| Games and Unity Editor | The companion hides and effects and sounds pause while a game or the editor has focus. Switch back to the desktop to resume. Unity Hub does not trigger a pause. |
| Language | Russian covers the tray, settings, character names and mixer. |

![Individual volume sliders for clicks, scrolling, purring and falls](docs/windows-mixer-en.png)

## Verification

A clean Windows Release build passed 104 logic checks and 36 game and editor pause checks. The rendering test exercised all six heroes and verified that all twelve mixer levels survived a settings reload. All six language files passed validation.

Game detection uses foreground-window information. Tests used controlled windows and simulated game identities. Some windowed games may be missed, and a fullscreen app may trigger a pause. Windows particle glows can differ from the macOS rendering.
## Build from source

On Windows with the .NET SDK and .NET Framework 4.8 Developer Pack, run `dotnet build windows -c Release` from the repository root. Find the executable in `windows/bin/Release/net48/`.

Based on [upstream 3204369](https://github.com/brocketdesign/cat-cursor/tree/3204369). The original project [has no declared license](https://github.com/brocketdesign/cat-cursor/issues/9). This fork adds no license to the original work.

[Original README and build instructions](https://github.com/brocketdesign/cat-cursor/blob/320436985a25f86e9e4518ab54f4dce4d7f83117/README.md)
