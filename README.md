# Cat Cursor · Windows

[Русский](README.ru.md) · [Original project](https://github.com/brocketdesign/cat-cursor) · [Original downloads](https://github.com/brocketdesign/cat-cursor/releases)

A little companion follows the pointer and taps where you click. When you need to concentrate, it can watch from the taskbar or hide completely.

**[Windows 10/11 installer](https://github.com/Keshbel/cat-cursor/releases/download/v1.4.0-win.8/Cat-Cursor-Setup.exe)** · [Portable ZIP](https://github.com/Keshbel/cat-cursor/releases/download/v1.4.0-win.8/Cat-Cursor-Windows.zip) · [Release notes](https://github.com/Keshbel/cat-cursor/releases/tag/v1.4.0-win.8)

![Six Windows heroes showing lightning, fire, ice, earthquakes, shadows and stardust](docs/windows-heroes.gif)

_Movement trails and click effects rendered by the Windows app. Choose one hero at a time in the tray menu._

## Quick start

1. Quit Cat Cursor from the tray before updating. Run `Cat-Cursor-Setup.exe` to install for your account and add a Start menu shortcut. For portable use, extract the ZIP and run `Cat Cursor.exe`. Both builds are unsigned.
2. Click the tray icon. Under **Behavior**, turn on **Observer mode** to have the companion sit by the taskbar and follow the pointer with its eyes.
3. Press **Ctrl + Alt + Shift + P** to hide it for 15 minutes. Press again to resume early. Choose 5, 15 or 30 minutes under **Pause**.

![Cursor settings](docs/windows-cursor-en.png)

## When does the pet hide?

**The `main` branch contains win.10.** The downloads above are for win.8. To try the new pause rules, [build from source](#build-from-source).

| Active window | What happens in win.10 |
| --- | --- |
| Maximized Codex, browser or editor | The pet stays with you unless another pause rule applies. A video playing in a regular browser tab does not trigger a pause. |
| Fullscreen video or browser in fullscreen mode | The pet hides. Exit fullscreen to bring it back. |
| Maximized video player such as VLC or mpv | The pet hides even when playback is paused. Cat Cursor checks the app name and window size, without inspecting playback. |

These rules work even when game detection is off. While hidden, the pet stops animating and its sounds and effects pause.

## New in 1.4.0-win.8

- **Stay close while working.** With the arrow visible, enable **Fade and mute while working**. Typing, dragging, rapid clicks and scrolling make the pet quieter and less visible. Leave **Keep clear of pointer** and **Reading mode** off for close tracking and accurate paw taps.
- **Follow the pointer.** With **Independent gaze**, the eyes lead and the head follows while standing, walking, running, dragging and tapping. The pet catches up faster and returns from window adventures when you move the mouse. Idle animation is smoother and shorter shakes trigger tricks.
- **Explore the desktop.** Pets can peek around edges, grip a moving window and jump between windows. Add up to two friends, choose idle activities and set their frequency.
- **Interact without clicking.** With interaction enabled, hover over your pet and hold left Ctrl + left Alt. Hold for half a second to pet, a second to feed, or move to carry.
- **Switch profiles automatically.** Assign an app to a profile. Leaving the app restores the previous profile. Pause rules take priority. You can also adjust power saving and use offline mode.

![Red crosses mark the pointer during observation, rest, clicks, running and dragging.](docs/windows-tracking.png)

Red crosses mark the pointer during observation, rest, clicks, running and dragging.

## Settings at a glance

| Panel | Try it |
| --- | --- |
| Behavior | Enable desktop adventures, focus mode or a new style each day. Adjust follow speed and cap the frame rate. The companion can fade over text and links. |
| Effects | Preview running and clicking without switching characters. Set intensity per hero, adjust effect size and opacity globally, or turn off trails while keeping click bursts. |
| Pause | Add an EXE to hide the companion whenever a matching process has focus, even with game pause off. |
| Profiles & files | Switch between Personal, Work, Relax and Games from the tray. Each remembers its own preferences. Share a character as a `.catcursor` file. |

### Observer mode and desktop adventures

Open **Behavior** to enable either mode or combine them.

| Observer mode | Desktop adventures |
| :---: | :---: |
| ![An orange cat sits by the taskbar and follows the pointer with its eyes](docs/windows-observer.gif) | ![A bear climbs the right edge of a window, sits on the title bar and returns to the taskbar](docs/windows-adventures.gif) |
| The cat stays by the taskbar as you move the pointer. | When you pause, the bear climbs the active window. Leave room above it and to its right. |

_The Windows app renders the pets on a simulated desktop. The climb plays at twice its normal speed._

### When the mouse rests

Each species has its own routine. The bear reaches for honey and the fox chases its tail. On longer breaks, your companion may nap by the taskbar.

![Three animation frames for the cat, bear, fox, bunny and dog](docs/windows-idle.png)

<details>
<summary>Show settings, effects, profiles and mixer</summary>

**Behavior**

![Behavior](docs/windows-behavior-en.png)

**Effects**

![Effects](docs/windows-effects-en.png)

**Pause**

![Pause](docs/windows-pause-en.png)

**Profiles & files**

![Profiles & files](docs/windows-profiles-en.png)

**Effect volumes**

![Effect volumes](docs/windows-mixer-en.png)

</details>

## Windows changes

| Area | Behavior |
| --- | --- |
| Heroes | Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound bring lightning, fire, ice, ground shocks, shadows and stars to Windows. Capes and effects react to motion and clicks. |
| Pointer | Keep the arrow visible, fade the companion at rest and align paw strikes with the actual click, even after a fast move. |
| Controls | The cursor panel opens first. Size ranges from 24% to 150% and opacity from 30% to 100%, with visible percentages. |
| Audio | A tray shortcut opens the mixer. Adjust six effects and six animal voices independently. At 10% master volume, a 50% channel plays at 5%. |
| Games and Unity Editor | The companion hides and effects and sounds pause while a game or the editor has focus. Switch back to the desktop to resume. Unity Hub does not trigger a pause. |
| Language | Russian covers the tray, settings, character names and mixer. |

## Updates

Enable **Offline mode** in Tools to disable update requests. Under **Profiles & files**, check manually or opt into checks at startup. The app asks before downloading and verifies the ZIP against the release SHA-256 checksum. Install it manually. If a download times out, get the ZIP from the [latest release](https://github.com/Keshbel/cat-cursor/releases/latest).

## Verification

The win.10 Release build passed 131 logic checks, 51 pause and resume checks and 41 companion checks. Separate runs covered all six heroes and the offline installer. The tracking sheet uses simulated pointer movements.

Tests used controlled windows and simulated app identities. Game detection can miss some windowed games. Windows particle glows can differ from the macOS rendering.

## Build from source

On Windows with the .NET SDK and .NET Framework 4.8 Developer Pack, run `dotnet build windows -c Release` from the repository root. Find the executable in `windows/bin/Release/net48/`. Build the offline installer with `dotnet build setup -c Release`.

## Project credits

[Didier B. (@brocketdesign)](https://github.com/brocketdesign) created [Cat Cursor](https://github.com/brocketdesign/cat-cursor), including the original Windows app and the macOS superheroes. The original project credits [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899) for the concept. [@Keshbel](https://github.com/Keshbel) maintains this independent Windows fork.

Based on [upstream 3204369](https://github.com/brocketdesign/cat-cursor/tree/3204369). The original project [has no declared license](https://github.com/brocketdesign/cat-cursor/issues/9). This fork adds no license to the original work.

[Original README and build instructions](https://github.com/brocketdesign/cat-cursor/blob/320436985a25f86e9e4518ab54f4dce4d7f83117/README.md)
