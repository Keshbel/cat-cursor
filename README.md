# Cat Cursor · Windows

[Русский](README.ru.md) · [Original project](https://github.com/brocketdesign/cat-cursor) · [Original downloads](https://github.com/brocketdesign/cat-cursor/releases)

A small animated companion follows your pointer. The Windows work in this fork explores how to keep it playful during everyday use and out of the way during games.

**Project credits**
[Didier B. (@brocketdesign)](https://github.com/brocketdesign) created [Cat Cursor](https://github.com/brocketdesign/cat-cursor), including the original Windows app and the macOS superheroes. The original project credits [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899) for the concept. [@Keshbel](https://github.com/Keshbel) maintains this independent Windows fork.

> [!IMPORTANT]
> This public branch contains the [upstream source at 3204369](https://github.com/brocketdesign/cat-cursor/tree/320436985a25f86e9e4518ab54f4dce4d7f83117) and documentation. The changes below are running in a local Windows build. The upstream project has [no declared license](https://github.com/brocketdesign/cat-cursor/issues/9), so publication of the modified source and binaries is on hold. Building this branch gives you the original app.

## What changed in the local Windows build

| Area | Behavior |
| --- | --- |
| Heroes | Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound bring lightning, fire, ice, ground shocks, shadows and stars to Windows. Capes and effects react to motion and clicks. |
| Pointer | Keep the arrow visible, fade the companion at rest and align paw strikes with the actual click, even after a fast move. |
| Controls | The cursor panel opens first. Size ranges from 24% to 150% and opacity from 30% to 100%, with visible percentages. |
| Audio | A tray shortcut opens the mixer. Adjust six effects and six animal voices independently. At 10% master volume, a 50% channel plays at 5%. |
| Games | Pause the overlay, reactions and sounds when a game takes focus. Switch away to resume. The setting is optional. |
| Language | Russian covers the tray, settings, character names and mixer. |

## Verification

A clean Windows Release build passed 104 logic checks and 32 game-mode checks. The rendering test exercised all six heroes and verified that all twelve mixer levels survived a settings reload. All six language files passed validation.

Game detection uses foreground-window information. Tests used controlled windows and simulated game identities. Some windowed games may be missed, and a fullscreen app may trigger a pause. Windows particle glows can differ from the macOS rendering.

[Original README and build instructions](https://github.com/brocketdesign/cat-cursor/blob/320436985a25f86e9e4518ab54f4dce4d7f83117/README.md)
