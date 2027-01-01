<div align="center">

<img src=".github/logo.svg" alt="WinDock logo" width="120" height="120">

# WinDock

**One Windows PC. A dock for every moment.**<br>
A glass dock for Windows with environments, live widgets and a Mac-style magnifying lens. Work apps from 9 to 6, games after hours, each with its own dock. It can even replace the taskbar.

[![Download WinDock.exe](https://img.shields.io/badge/Download-WinDock.exe-FFB547?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/obrenoalvim/windock/releases/latest/download/WinDock.exe)

[![License: MIT](https://img.shields.io/badge/license-MIT-FFB547)](LICENSE)
[![GitHub stars](https://img.shields.io/github/stars/obrenoalvim/windock?style=flat&logo=github&color=3b9eff)](https://github.com/obrenoalvim/windock/stargazers)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](src/WinDock/WinDock.csproj)
[![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#faq)

**English** · [Português](README.pt-BR.md)

[Install](#install) · [Quick start](#quick-start) · [The dock](#the-dock) · [Widgets](#widgets) · [Shortcuts](#shortcuts) · [Environments](#environments) · [FAQ](#faq) · [Build](#build) · [Landing page](https://windock-app.vercel.app)

<img src=".github/demo.gif" alt="WinDock demo: icons grow under the pointer and each environment swaps the dock" width="860">

</div>

---

WinDock draws its own dock on the edge of every screen that you pick (bottom, top, left or right): your apps, folders and widgets on a glass bar, with the icon under the pointer growing like on a Mac. Each **environment** (Work, Games, Study, Weekend...) has its own apps, widgets and color, and switches on a schedule, with the mouse wheel or with a hotkey. Switching is instant.

Inspired by [PrimoDock](https://dock.oprimo.dev/) for macOS. Free and open source.

## Install

You do not need to install .NET or anything else. It is a single file.

1. **Download** [`WinDock.exe`](https://github.com/obrenoalvim/windock/releases/latest/download/WinDock.exe) (about 75 MB, everything included). It needs Windows 10 version 2004 or newer.
2. **Double-click it.** If Windows shows a blue "Windows protected your PC" screen, click **More info**, then **Run anyway**. That screen appears because the file is not code-signed yet.
3. **The dock appears** on every screen, with a welcome tour that sets up your apps, games and look in two minutes. Replay it any time from the tray menu. WinDock also puts an icon in the system tray.
4. It starts with Windows from then on. Turn that off in the **Dock** tab, the dock menu or the tray menu if you prefer.

To remove it: right-click the dock and pick **Exit**, then delete `WinDock.exe` and the folder `%APPDATA%\WinDock`.

## Quick start

1. Open the settings (right-click the dock, the tray icon, or `Ctrl+Alt+W`). The **Environments** tab has one card per environment.
2. Click **+ Program** on a card and pick apps, Microsoft Store apps, Steam, Epic, GOG, EA, Ubisoft and Battle.net games, or a **Folder...** to stack in the dock (Downloads is a good one).
3. Turn on the **widgets** you want for that environment: clock, world clock, weather, music, Claude usage, Pomodoro, stopwatch, timer, interval training, countdown, progress, activity, network speed, battery, disk, site status, peripherals battery, microphone, note, to-do, water, currency, reminders, screen time, RigDeck, Steam, Epic, GOG, EA, Ubisoft and Battle.net games, uninstaller, converter, shelf, cleanup, color picker, snippets, clipboard, unit converter, calculator, password generator, QR code, screenshots and keep awake.
4. Under **Schedule**, pick the days and hours the environment is active. Or skip it and switch by hand: scroll the mouse wheel over the dock, press `Ctrl+Alt+1..9`, or pick one in the menu of the dock (right-click the glass). Under **Turn on when opened**, pick programs that turn the environment on while they are open.

Programs in the **Always pinned** card show in every environment, before the others.

## The dock

- **Magnifying lens.** The icon under the pointer grows from its base, past the edge of the glass, and pushes its neighbors. Pick the effect (none, scale, magnify), the magnification, the lens width and the icon size in the **Dock** tab.
- **Open apps.** A dot under an icon means the app is open; the colored bar marks the window in front. Apps you have open but did not pin show after a divider, so the dock also works as a taskbar. A program split over several exes with the same icon (Google Play Games) takes one slot, and shortcuts like Discord's light up the icon you pinned.
- **Unread badges.** A red count on the icon of WhatsApp, Teams, Mail and any app that puts a badge on the Windows taskbar, and on windows whose title starts with a count, like "(3) WhatsApp" in the browser. An app that flashes its taskbar button to ask for attention gets a dot.
- **Live previews.** Rest the pointer on an open app to see each of its windows live, with a close button.
- **Folder stacks.** A pinned folder opens as a grid of its newest files. Downloads shows a badge with how many new files arrived. Drag a file out of the stack into any app.
- **Environments.** Each one has its apps, widgets and accent color. The dock changes color when you switch, and a label shows the new environment.
- **Windows follow the environment** (optional). When you switch, the windows of the previous environment step aside and come back when you return. Programs that are always pinned stay visible everywhere.
- **Every screen.** The dock shows on each monitor by default, or on the one you pick, and follows monitors as they come and go. With **Each screen has its own dock**, every screen lists the windows open on it and can sit on an environment of its own (scroll or right-click the dock of that screen).
- **The Windows basics stay.** When the Windows taskbar is out of sight (replaced, or set to hide automatically), the dock brings Start, the internet status (Wi-Fi name and signal, Ethernet, no internet), the volume, the battery with time left, the clock and calendar, the tray icons and show desktop. Start sits at the left end, like on Windows, and the rest together at the right. Network, sound, microphone and battery share one pill like on Windows 11; click the microphone to mute it. The `^` button lists the apps of the tray, to open or quit them without the Windows taskbar.
- **Sound.** Scroll on the speaker to change the volume, middle-click to mute, click for a panel with a volume slider, every output device to switch to with one click (speakers, headphones, monitor), the mixer and the sound settings.
- **Volume per app.** The same panel has a slider for each app that plays sound, plus the system sounds. Right-click an output device to favorite it; double-click the volume icon to swap between favorites.
- **Quick settings.** A panel for Wi-Fi, Bluetooth, night light, do not disturb, project and screen brightness, so you do not open the Windows settings for them.
- **Looks.** Icon styles (original, plate, squircle, glass, monochrome, duotone, gray) and widget styles (colorful, match the dock, environment color, graphite).
- **Replace the taskbar** (optional). The Windows taskbar hides for good while WinDock runs. The `^` button shows it for a moment, with its tray icons.
- **Safe by design.** The taskbar, the reserved screen space and any hidden window come back when WinDock closes. If WinDock crashes, a small watchdog process puts everything back.
- **Reserve screen space** so maximized windows stop at the dock, or **hide automatically** so it slides away until the pointer touches the edge of the screen.
- **Full screen aware.** The dock steps aside while a game or video runs in full screen.
- Program groups: put up to 12 pinned programs behind one dock icon with **Group with next** in the icon menu, and click it to pick one.
- Look and sound: each environment can change the wallpaper and the sound output when you enter it. One button brings your own wallpaper back.
- Window positions: each environment can remember where its windows go and arrange them on request, on entering it or when its programs open. With Undo, and never over a full-screen game.
- Fifteen themes in the **Dock** tab: Dark, Light, Midnight, Neon, Canarinho, Aqua, Sunset, Paper, Forest, Mocha, Cherry, Mint, Lavender, High contrast and Floating (no bar, icons over the desktop). Or build **My theme**: bar colors, transparency, border, roundness and dot, with readable text picked for you, and a short text to share it. Any monitor, drag files or programs onto the dock to pin them, and too many icons shrink to fit.

## Widgets

| Widget | What it shows | Click | Other |
|---|---|---|---|
| Clock | Time and date | Opens the calendar and notifications | Steps aside when the dock already shows the Windows clock |
| Weather | Temperature and condition, blue by day and indigo at night | Panel with feels like, high and low, and the next hours | Type the city on the environment card, or leave it empty to use the Windows location; data from Open-Meteo |
| Music | What plays in Spotify, the browser or any player: square, the cover; wide, the cover, title, artist and progress with play and pause, or with every control (like PrimoDock), or over the blurred cover | Panel with every player that has media, side by side, each with previous, play and next, and the lyrics following the song (off by default; sends the song and artist names to lrclib.net) | Hides while nothing plays |
| Claude usage | The 5-hour session and 7-day week of your Claude plan | Panel with the reset times, the weekly pace, a refresh and the open Claude Code sessions with their state | Turns red at 90%; notifies at 80% and 95%; needs Claude Code signed in on the PC. Optional notice when a session waits for you or finishes (adds four hooks to the Claude Code `settings.json`; off in the same panel) |
| Pomodoro | 25 min focus, 5 min break, 15 min every fourth | Start or pause | Counts the cycles done today; right-click to reset or pick the mode; notifies at the end. **Smart** mode waits until you stop typing or using the mouse for 8 seconds, shows the extra time and adds 25% of it to the break; **Classic** breaks when the time ends. The mode is set on the environment card or by right-click |
| Stopwatch | Elapsed time | Start or pause | Right-click to mark a lap or reset; keeps the time after a restart |
| Calendar | Today and the month, with a dot on the days with events | Open the month; click a day to see its events | Brazilian national holidays as an option; link to an iCal agenda (Google Calendar, Outlook); arrows or the wheel change the month |
| Timer | Countdown with a ring | Start or pause | Scroll to set the minutes, which are remembered; notifies at the end, even in another environment or after a restart |
| Interval training | Time left in the phase and the set | Panel to start, pause, skip or start over | Get ready, effort, rest and sets are yours; a sound at each change and a notice at the end |
| News | How many headlines are new | Panel with up to 15 headlines from an RSS or Atom feed; click to open | One read every 10 minutes, only while the widget is on the dock |
| GitHub | How many pull requests and issues wait for you | Panel with reviews requested, your repos' pull requests from others and your failing checks; click to open | Needs the [GitHub CLI](https://cli.github.com) signed in (`gh auth login`). Uses your own login, stores no token; one read every 10 minutes, only while the widget is on the dock |
| Site status | Whether a site answers and how fast | Panel with the last 20 checks, check now and open the site | One check a minute, only while the widget is on the dock; can warn when the site goes down and when it is back |
| Countdown | Days left to a date | | Set the date and name on the environment card; Christmas by default |
| World clock | The time in another city and the difference to yours | | Pick the city and 12 or 24 hours in its settings |
| Progress | How much of the day has passed | Cycles day, week, month, year | |
| Activity | Processor and memory use | | |
| Network speed | Download and upload right now | | |
| Battery | Charge, or plugged in | | Time left in the tooltip |
| Disk | A ring with the used space and the drive letter | Panel with every drive; click one to show it on the dock, or open it in Explorer | Notifies once when the drive shown has less than 10% free |
| Local servers | How many development servers are open | Panel with port, program and project folder; click one to open it in the browser, copy the address or stop it | Show all ports lists every program that listens; nothing is saved |
| Peripherals | Battery of Bluetooth devices and Logitech mice and keyboards (through their receiver) | Panel with the charge and charging state of each one | Notifies when one runs low |
| Note | A short note that stays in the dock; square, a small post-it with the text | Opens an editor | Saved with the environment |
| Microphone | Whether the microphone is on | Mutes or unmutes it | Red while muted |
| To-do | How many tasks are left and the next one; square, the count with a ring of what is done | Panel to add (type and Enter), check off and remove tasks, and clear the done ones | Saved with the environment |
| Reminders | A bell with the time of the next one | Panel with the list, and a text, a time and "Every day" to add one | Up to 20, saved without encryption. Warns with the dock hidden or another environment open; if the PC was off, the notice comes when WinDock starts |
| Habits | A ring with how many habits are done today | Panel to mark today or fix one of the last 7 days, with the streak of each habit | Turns the day by itself at midnight |
| Screen time | The time in front of the PC today | Panel with today, yesterday and the 8 most used programs of the day | Stops counting after 5 minutes away (2 hours in full screen). Keeps only the program name and the time, for 7 days, on this PC |
| Water | Cups of water today and the goal | Add a cup | Scroll to add or remove; resets at midnight and tells you when you reach the goal (8 cups, or your own) |
| Currency | One currency in another and the change since the previous business day | Swap the pair | Pick the currencies in its settings; daily rates of the European Central Bank from frankfurter.dev |
| RigDeck | The RigDeck mark and how many shortcuts you have | Panel with PC controls (mic, volume, media, lock, screenshot) and your shortcuts: one app, a site, a command, a key combo, a sound, or a combo that does several at once, each app on the monitor you pick or in full screen | [RigDeck](https://github.com/obrenoalvim/rigdeck) as a widget, no server needed. Right-click a shortcut to close what it opened; a shortcut to a folder lists its files; saved with the environment |
| Steam games | The Steam logo and how many games are installed | Panel with a search box; click a game to launch it | **Installed** or **All**: All also lists the games you own but have not installed (click installs; needs your Steam game details public) |
| Epic games | The Epic logo and how many games are installed | Panel with a search box; click a game to launch it | Installed games only, because Epic keeps the rest of the library behind its login |
| GOG, EA, Ubisoft and Battle.net games | The launcher logo and how many games are installed | Panel with a search box; click a game to launch it | Installed games only, read from each launcher's records in the Windows registry. Same panel as Steam and Epic |
| Uninstaller | A drop target | Drop dock apps, shortcuts or files on it | Finds each program in the registry, the Store or Steam and uninstalls it through a queue; the leftovers go to the Recycle Bin |
| Converter | A drop target | Drop images, video, audio or documents on it and pick a format | FFmpeg, LibreOffice and pdftotext do the work in a queue with progress; the copy lands next to the original. Missing FFmpeg or LibreOffice can be installed with winget |
| Shelf | A drop target with the files it holds | Drop files from any folder, then drag them all out at once or copy them to paste with `Ctrl+V` | The files stay where they are |
| Keep awake | A cup, with the time left | Click to stop the PC from sleeping and the screen from turning off; scroll to pick 30 min, 1, 2 or 4 hours | Always starts off when WinDock opens, and lets go when the widget leaves the dock |
| Calculator | A calculator icon | Panel with a field for the expression and the result as you type; Enter copies it | Understands `200 + 10%`, powers and parentheses, with comma or dot. Remembers the last 5 until WinDock closes |
| Draw | An icon and the last result | Panel to flip a coin, roll a die or draw from a list | Die of 2 to 100 sides; the list can leave out who already came up |
| Scoreboard | The two highest scores | Panel with 2 to 6 players, reset and undo | Steps of 1, 5 or 10; names and points stay after a restart |
| Power | An icon, or how long until the PC shuts down | Panel to lock, sleep, sign out, restart or shut down | Shut down, sleep or lock in 1 to 720 minutes, with a notice one minute before; closing WinDock cancels it |
| Counter | The number of the first counter | Panel to count up and down, up to 6 counters | Own step from 1 to 1000; each one can go back to zero every day |
| Clipboard | A clipboard icon | Panel with the last 20 texts you copied; click one to copy it again, pin the ones you want to keep | Kept in memory only, gone when WinDock closes. Up to 10 pinned texts are saved, without encryption. Copies that password managers mark as private are skipped |
| Quick search | A magnifying glass | Search box for programs, games, windows, environments and saved texts, also on `Ctrl+Alt+F` |  |
| Snippets | A copy icon | Panel with your saved texts; click one to copy it | Up to 30 texts, saved without encryption, so not a place for passwords |
| Password generator | A padlock icon | Panel with a ready password, 8 to 64 characters, and which characters to use | The password is never saved, and the copy stays out of the Windows clipboard history |
| QR code | A QR code icon | Panel with a text box and the code, ready for the phone camera; the image can be copied | Up to 213 characters (accents count as two). Made on the PC, nothing goes to the internet and the text is not saved |
| Screenshots | A camera icon | Panel with the last 12 captures of the Windows Screenshots folder: click to copy, drag to use the file in another program | Opens the folder |
| Photos | A photo from a folder of yours, changing every 1, 5, 15, 30 or 60 minutes | Panel with the whole photo, previous, next, open, show in folder and choose folder. Read only; photos kept only in the cloud are skipped | Changes the photo with the wheel |
| Unit converter | Two arrows icon | Panel that converts length, mass, temperature, volume, area, speed and data while you type | Click the result to copy it |
| Color picker | The last color picked | Pick a color from any screen; click or Enter copies the code, Esc cancels, the arrows move one pixel | The tooltip lists the last eight colors |
| Copy text from screen | An icon | Click, mark an area and its text is copied, read by Windows, offline; Esc cancels | Right-click, Recent texts lists the last five, in memory only |
| Cleanup | A broom | Scans the Recycle Bin, old temp files, dead shortcuts, crash dumps, browser and developer caches and old installers in Downloads | Cleans only what you pick, after a second click |

**Options, per widget.** Right-click a widget and pick **Settings** to open its options in a window of their own, each with a one-line explanation: Pomodoro (focus time, short and long break, rounds until the long break, start the next focus by itself, and in Smart mode the stopped time and the break bonus), Timer (time), Clock (24 or 12 hours, seconds), Weather (°C or °F), Claude (the two usage notices and the alert look) and Peripherals (low battery limit). Values stay inside a safe range, and each environment keeps its own. On the Pomodoro, the same window starts with Classic and Smart side by side, each with a timeline and what it does, and you pick one by clicking its card.

**Square or wide, per widget.** Right-click a widget on the dock and pick **Square** or **Wide**. Square is the size of an icon: the main value, a ring for progress and timers, two rings for Claude (the 5-hour session outside, the week inside), the cover for music. Wide shows more detail. Music has three wide looks: **Wide, pause only**, **Wide with controls** and **Cover as background**. Widgets you never sized follow **Square widgets by default** in the **Dock** tab (on by default; the note stays wide unless you pick square). The environment card lists the size of each widget too.

**Rearrange.** Drag a widget along the dock to move it, or right-click it and pick **Move left** or **Move right**. The order is saved with the environment.

Widgets keep running when you switch environments, so a Pomodoro started at work still finishes on time.

## Shortcuts

| Keys | What it does |
|---|---|
| `Ctrl+Alt+W` | Open or hide the settings window |
| `Ctrl+Alt+1` ... `9` | Switch to the 1st ... 9th environment |
| `Win+1` ... `9` | With the taskbar replaced: open the 1st ... 9th app of the dock, like a click (`Win+Shift`: a new window) |
| `Ctrl+Alt+F` | Quick search: type to open programs, games, windows and environments, copy a saved text or do math. `Enter` opens, `Ctrl+Enter` opens another window, `Esc` goes back |
| `Ctrl+Alt+B` | Use the dock with the keyboard: arrows, `Home` and `End` move, a letter jumps to a name, `Enter` opens, `Shift+F10` shows the menu, `Esc` goes back to where you were |
| `Esc` | Close the settings window (the app keeps running) |

| Mouse on the dock | What it does |
|---|---|
| Click an app | Open it, bring its window to the front, or minimize it if it is already in front. Several windows: shows them to pick one |
| `Shift`+click or middle click | Open a new window |
| `Ctrl`+click | Show the program in File Explorer |
| Right-click an app | New window, recent files, pin or unpin (this environment or all), show in Explorer, close windows, end process |
| `Ctrl+Shift`+click a program | Run it as administrator |
| Right-click the glass, **Open this environment's programs** | Opens them one by one and skips what is already open |
| Right-click a program in the settings | Rename it, change its icon or go back to the original one |
| Right-click a pinned program, **Separator after this** | Split the pinned programs into groups; right-click the line to remove it |
| Drag an icon sideways | Move it; drag it up and let go to remove it (with **Undo**) |
| Rest on an open app | Live preview of its windows |
| Scroll the wheel | Switch to the previous or next environment |
| Right-click the glass | Environments, replace taskbar, hide automatically, windows follow, start with Windows, settings, exit |
| Drop files on an app | Open them with that app |
| Drop files on a pinned folder | Move them there (copy with `Ctrl` or from another drive, `Shift` to force a move) |
| Drop files or programs on the glass | Pin them to the current environment |
| Drag a site from the browser to the dock | Pin the site to the current environment, with the site's icon |

## Environments

Starter environments are installed on first run: **Work** (Mon-Fri 09:00-18:00), **Games** (Mon-Fri 18:00-09:00), **Study** (manual) and **Weekend** (Sat-Sun). Programs that are not installed on your machine are left out.

WinDock copies your settings and environments once a day to `%APPDATA%\WinDock\backups` and keeps the last 14 days. If a file gets damaged, the newest good copy comes back by itself. To go back to an earlier day, use **Automatic copies** in the dock settings.

Environments live in `%APPDATA%\WinDock\presets` as JSON, and the settings window edits them for you:

```json
{
  "id": "jogos",
  "name": "Games",
  "glyph": "🎮",
  "accent": "#7C5CFF",
  "schedule": [
    { "days": "Mon-Fri", "start": "18:00", "end": "24:00" },
    { "days": "Mon-Fri", "start": "00:00", "end": "09:00" }
  ],
  "items": [
    { "name": "Steam", "target": "%ProgramData%\\Microsoft\\Windows\\Start Menu\\Programs\\Steam\\Steam.lnk" },
    { "name": "Downloads", "target": "%USERPROFILE%\\Downloads" }
  ],
  "widgets": [
    { "kind": "clock" },
    { "kind": "timer", "minutes": 10 },
    { "kind": "countdown", "date": "12-25", "label": "Christmas" }
  ]
}
```

`days` accepts `Mon-Fri`, `Sat,Sun`, `Fri-Mon`. `end` is exclusive and `24:00` means midnight. The first environment (by file name) that matches the current time wins. `target` is an `.exe`, `.lnk` or folder (environment variables work). Store apps and games are saved as a launcher (`target` plus `args`, `icon` and an `appId`), for example `steam://rungameid/1243130`. Widget kinds: `clock`, `worldclock`, `weather` (`label` is the city), `music`, `claude`, `pomodoro`, `stopwatch`, `timer`, `countdown`, `progress`, `activity`, `network`, `battery`, `disk` (`text` is the drive, like `C:\`), `peripherals`, `mic`, `note` (`text` is the note), `todo` (`text` holds one task per line, `[x] ` in front of the done ones), `water`, `currency`, `rigdeck` (`text` holds its shortcuts as JSON, made in the panel), `steam` (`text` set to `all` also lists the games you have not installed), `epic`, `gog`, `ea`, `ubisoft`, `battlenet`, `uninstall`, `convert`, `shelf`, `cleanup`, `colorpicker`, `snippets`, `clipboard`, `units`, `calc`, `password`, `qrcode`, `reminders`, `habits`, `shots`, `usage` and `awake`. `size` is `square` or `wide` (music also takes `full` and `backdrop`); leave it out to follow the default. A countdown `date` is `yyyy-MM-dd` for a fixed day or `MM-dd` to repeat every year.

### The old taskbar mode

Before the dock, WinDock swapped the pinned apps of the real Windows taskbar. That still works: turn on **Also swap the Windows taskbar pins** in the **Dock** tab. Each switch then rewrites the taskbar pin storage (the `Taskband` registry key and the `User Pinned\TaskBar` shortcuts) and restarts `explorer.exe` behind a picture of the taskbar. **Restore original taskbar** brings back the pins you had before WinDock touched them.

## FAQ

**Does it replace the taskbar?** Only if you turn it on. By default the dock sits above the taskbar. With **Replace the Windows taskbar** on, the taskbar hides, and the dock brings Start, the clock and quick settings. The `^` button shows the real taskbar for its tray icons. Close WinDock and the taskbar is back exactly as it was, even after a crash.

**What does the watchdog do?** When WinDock hides the taskbar or a window, it starts a tiny copy of itself (`WinDock.exe --watchdog`) that only waits. If WinDock ends for any reason, the watchdog shows the taskbar and every hidden window again. If both are killed, the next start of WinDock cleans up.

**Does the Claude usage widget read my chats?** No. It reads only the two usage percentages and their reset times, from the same Anthropic endpoint Claude Code uses, with the sign-in Claude Code already keeps on this PC. WinDock asks every five minutes at most. Claude Code renews that sign-in only while it runs, so when it has expired (after the PC was off for the night) WinDock renews it the same way Claude Code does and saves the new one in the same file, so Claude Code keeps working. It sends the sign-in nowhere but Anthropic (api.anthropic.com and platform.claude.com).

**What does the weather widget send?** Only the city you typed, to Open-Meteo (free, no account), and then its coordinates to get the forecast, every 10 minutes while the widget is on the dock (far below the free limit of 10,000 calls a day). With the city empty it asks Windows for the location, which works only if desktop apps may use it in the Windows privacy settings.

**What does the calendar read?** Only the address you paste, to read the events every 15 minutes, and only while the widget is on the dock. The address stays on this PC, in the environment file, and is left out when the environment is exported.

**What happens when I pin a site?** WinDock opens its page once to get the icon, straight from the site, with no third-party service and no cookies, and keeps it on this PC.

**Are environments virtual desktops?** No, they work on the desktop you are on. With **Windows follow the environment** on, the windows of other environments are hidden instead, and they return when you switch back. Windows that run as administrator (like Task Manager) cannot be hidden by a normal app and stay where they are.

**Why did the dock hide while I play?** WinDock steps aside when the window in front covers the whole screen, like a game or a video in full screen.

**Do the unread badges read my messages?** No. Windows keeps the number each app puts on its taskbar icon in its notification database; WinDock reads only those numbers, read only, and never the text of a notification.

**Does it check for updates?** Every few hours it asks GitHub (api.github.com) for the tag of the latest release, and nothing else. A newer version shows in the tray menu and the **Dock** tab with a download link; nothing is downloaded or installed by itself. Turn it off with **Tell me when a new version is out**.

**Does it slow the PC down?** At rest it uses about 0.2% of one processor core and around 230 MB of private memory, most of it the .NET runtime packed inside the single exe (measured on Windows 11, see `TODO PERFORMANCE.md`). It listens to Windows window events instead of polling.

**Which programs can it pin?** Any `.exe`, `.lnk` or folder, Microsoft Store apps, and installed Steam, Epic, GOG, EA, Ubisoft and Battle.net games. A running game lights up its pinned icon.

**Does it work on Windows 10?** It uses no Windows 11 only API, but it has only been tested on Windows 11. Reports from Windows 10 are welcome.

**Is it safe? Why does Windows warn me?** The code is all in this repository. The warning is Windows being cautious with an unsigned file. WinDock changes only your own user's settings: the taskbar visibility and auto-hide while replacing it, and, in the old taskbar mode, the taskbar pins.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.

```powershell
dotnet run --project src/WinDock
dotnet test
dotnet publish src/WinDock -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

`WinDock.exe --exit` closes a running WinDock cleanly, which is handy before rebuilding. Set `WINDOCK_HOME` to keep the settings in another folder. Layout: `Models/` (environments, schedule, settings), `Services/` (window tracking, taskbar and watchdog, launchers, taskbar pins, tray), `ViewModels/` (dock tiles, widgets, MVVM Toolkit), `Views/` (dock window, lens panel, previews, folder stacks, settings) and `Themes/` (XAML).

## License

[MIT](LICENSE). Bundled fonts (Michroma, Space Mono) are under the SIL Open Font License.
