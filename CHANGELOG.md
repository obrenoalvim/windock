# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added
- A site pinned to the dock shows the site's own icon instead of the first letter of its name. Sites already pinned get it the next time you open them from the dock.
- Calendar widget: paste the address of an iCal agenda (Google Calendar, Outlook) to see the events: a dot on the days with events, the list of the chosen day, and the next event in the tip. The address stays on this PC and is read every 15 minutes while the widget is on the dock.
- Error log: the tray menu has "Show error log", and clicking the error notice opens the file. The file keeps at most 1 MB in error.log, with the previous part in error.old.log.
- Color picker: right-click the widget to copy one of the last 8 colors again, from Recent colors. The chosen color moves to the front of the list.
- GitHub widget: shows how many pull requests and issues wait for you, with a panel that lists reviews requested, other people's pull requests on your repos and your failing checks; click one to open it. It runs the `gh` command with your own login and stores no token. It needs the GitHub CLI installed and signed in.
- Clock and world clock: a new Face option, Digital or Analog, in each widget's settings. The analog face draws a clock with hands beside the date (clock) or the city, the difference and AM or PM, or the 24-hour time in small digits (world clock). The icon in the dock's side or small view and the tip keep the digits.

### Fixed
- World clock: in the 12-hour format the time shows AM or PM, so you can tell if it is morning or night in that city. The 24-hour format does not change.
- News: a headline older than a day shows its age in days, not in hundreds of hours.
- Converter: videos from phones and cameras that carry extra data, and MP4 or MOV files with subtitles, convert to MKV. They always failed before. The subtitles are kept.
- Folder stack: dragging a file out of the open list works again.
- An icon opened with Win+number, one that bounces to ask for attention or one that gets a file dropped on it keeps growing under the mouse. It used to stop growing until WinDock restarted.

## [0.8.0] - 2026-12-25

### Added
- Program groups: put up to 12 pinned programs behind one dock icon, from the icon menu or the environment settings. A click opens the list, a badge adds up the notices, and Undo brings everything back. On the Windows taskbar they stay as separate pins.
- Local servers widget: the development servers open on this PC, with port, program and project folder, and whether the network can reach them. Click to open in the browser, copy the address or stop the program with a second click. Show all ports lists the rest.
- Power widget: shut down, sleep or lock after a while, from 1 minute to 12 hours. A notice on the screen one minute before has Cancel and 15 more minutes. It waits while you are using a full screen app, but not when a film is left playing. If the PC slept past the time, nothing runs.
- Copy text from screen widget: click, mark an area and its text goes to the clipboard, read by Windows itself, offline. For errors that cannot be copied, videos, images and scanned PDFs.
- Each environment can bring its own wallpaper and sound output, changed once when you enter it. Your own wallpaper is kept, per monitor, and one button brings it back.
- Window positions per environment: save where the open windows of its programs are and put them back from the menu, on entering the environment (off by default) or when Open environment starts them. Undo puts them back, a missing monitor falls back to the main one, and exports leave the positions out.
- My theme: pick the dock colors, transparency, border, roundness and dot color in Settings, Dock tab. It starts from the theme in use, the text color is chosen by contrast, and Copy theme and Paste theme share it as a short text.
- Quick search: `Ctrl+Alt+F` or the new Quick search widget opens a box to find programs, games, open windows, environments and saved texts, or to do math. What you open most comes first.
- Dock at the top of the screen: pick Bottom or Top in Settings, Dock tab. The lens, previews, panels and menus open downwards, and the reserved space and automatic hiding follow the chosen edge.
- Dock on the left or right side of the screen: icons stack vertically, the lens grows into the screen and every widget uses its square version there. Your widget sizes come back when the dock returns to the bottom or top.
- Pinned programs in Settings work from the keyboard: arrows to move between them, Ctrl+arrow to change the order, Delete to remove and Shift+F10 for the menu. Screen readers announce the name and position.
- Photos widget: a picture frame for a folder on your PC, changing by itself every 1 to 60 minutes. Reads only, never changes a file and never downloads one from the cloud.
- Lyrics in the music panel, following the song. Off by default: it asks first, because the song and artist names go to lrclib.net.
- Power widget: lock, sleep, sign out, restart or shut down, now or in 15, 30, 60 or 120 minutes. Signing out, restarting and shutting down ask twice, and a scheduled shutdown warns one minute before.
- Weather panel: humidity, wind, the chance of rain by hour, when to expect rain and the forecast for tomorrow. A missing value no longer throws the whole forecast away.
- News widget: the latest headlines of an RSS or Atom feed, how many are new since you last looked, and a click to open them in the browser.
- Scoreboard widget: points for 2 to 6 players in steps of 1, 5 or 10, with undo, reset and a mark on who is ahead.
- Site status widget: shows whether an address answers and how fast, with the last 20 checks and an optional notice when it goes down or comes back.
- Interval training widget: effort and rest sets with a sound at each change. It goes on in the right phase after a restart.
- Use the dock with the keyboard: `Ctrl+Alt+B`, then arrows, a letter, `Enter`, `Shift+F10` and `Esc`. Screen readers announce each item.
- An environment can turn on by itself while a program you pick is open, and give way when it closes. Switching by hand always wins.
- Counter widget: up to 6 counters with a name and their own step, reset by hand with Undo or every day.
- Draw widget: flip a coin, roll a die of 2 to 100 sides or draw from your own list, with the option to leave out who already came up.
- Open all the programs of an environment at once, from the dock menu. What is already open is skipped.
- Rename a pinned program and give it your own icon: right-click it in the settings.
- Run a program as administrator: from its menu or with Ctrl+Shift+click.
- Separators between pinned programs: right-click a pinned program or use + Separator in the settings.
- Export an environment to a file and import it on another PC. What you wrote in the widgets and the schedule stay out of the file, and the programs are listed for you to check before anything is created.
- Find a widget in the settings by its name or by what it does, and hover any widget to read what it is for.
- Sound on notices, in the Dock tab: turn off the sound of the widget notices. What you just copied no longer makes a sound, and notices that arrive together ring once.
- Duplicate an environment with its programs and widgets, and Undo after deleting one. The schedule and the reminders stay out of the copy, so nothing switches or warns twice.
- Calendar widget: today on the dock and the month in the panel, with the Brazilian national holidays when Windows is set to Brazil or the option is on. Worked out on the PC.
- Laps on the stopwatch: right-click it while it runs. The tooltip shows the last three.
- Screen time widget: how long each program was in front today, with yesterday's total. Only the name of the program and the time are kept, for 7 days, on this PC, and it can all be cleared.
- Screenshots widget: the last 12 captures of the Windows Screenshots folder. Click one to copy it, or drag it into another program.
- Unit converter widget: length, mass, temperature, volume, area, speed and data. A click on the result copies it.
- Reminders widget: a text and a time, once or every day, with a notice when it is due. It also warns with the dock hidden or another environment open, and what came due while the PC was off shows up when it is back on.
- Automatic copies: settings and environments are copied once a day to `backups` in the WinDock data folder, the last 14 days kept. A damaged file is restored from the newest good copy, and a power cut while saving no longer breaks it.
- The settings list the automatic copies by day, with Restore and Undo.
- Habits widget: mark what you did today and see the last 7 days and the streak of each habit.
- Disk widget: free space of a drive on the dock and all of them in the panel, with a notice when it drops below 10%.
- QR code widget: type a text or link and point the phone camera at the screen. It is made on the PC, nothing goes to the internet and the text is not saved. The image can be copied.
- Drag the programs of an environment to change their order in the settings window.
- Calculator widget: type an expression and see the result right away, with percentages like `200 + 10%`. Enter copies it.
- Password generator widget: 8 to 64 characters, never saved, and the copy stays out of the clipboard history.
- Keep awake widget: click to stop the PC from sleeping, with an optional limit from 30 minutes to 4 hours.
- Clipboard widget: the last 20 texts you copied, one click to copy again. Pin up to 10 to keep them; the rest stays in memory only, and copies marked as private by password managers are skipped.
- Snippets widget: keep texts you use often and copy one with a click. An unfinished text is still there when you come back to the panel.
- Recent files in the menu of an app: the last eight files that app opens. It follows the Windows setting that keeps recent files, so nothing shows when that is off.
- Color picker widget: click it, point at any pixel on any screen and the color code goes to the clipboard. It keeps the last eight colors.
- Currency widget: the value of one currency in another and the change since the previous business day, from the European Central Bank rates. Click to swap the pair.
- Drag a site from the browser onto the dock to pin it, from the address bar or from a link.
- Narrator and other screen readers read the name of each app and widget on the dock, whether the app is open and how many notifications it has.
- World clock widget: the time in one of 13 cities, with the difference to your own time.
- Water widget: click for each cup, scroll to correct, with a daily goal and a notice when you reach it. It starts over at midnight.
- Dropping files on a pinned folder moves them there, like File Explorer: Ctrl copies, Shift moves, and another drive copies. Windows handles conflicts and undo.
- Six dock themes: Forest, Mocha, Cherry, Mint, Lavender and High contrast.
- The `WINDOCK_HOME` environment variable keeps the settings in another folder.
- Clicking an app pulses its icon until its window appears, and a second click during that wait no longer opens a second instance.
- When something fails, WinDock shows a notice once per session pointing to Report a problem in the tray menu, while every failure still goes to the error log.

- Smart mode for the Pomodoro widget. When the focus time ends while you are still typing or using the mouse, the dock does not interrupt: it shows the extra time and waits until you stop for 8 seconds, then starts a break that is 25% of the extra time longer. Pick Classic or Smart on the environment card, where the difference is explained, or by right-click. Classic stays the default. Only the time since your last input is read, never what you type.

- Widget options. Right-click a widget and pick Settings to open its options in a window of their own, each with a short explanation. Pomodoro: focus time, short break, long break, rounds until the long break, starting the next focus by itself, and, in Smart mode, how long you must be stopped and the break bonus. Timer: its time. Clock: 24 or 12 hours and seconds. Weather: Celsius or Fahrenheit. Claude: the two usage notices and the alert look. Peripherals: the low battery limit. Values stay in range and each environment keeps its own.
- Pomodoro mode cards. In the Pomodoro settings, Classic and Smart sit side by side, each with a timeline and an explanation using your own times, and you pick one by clicking its card. The Smart-only options show up when Smart is picked.

### Fixed
- When the settings file cannot be written, switching environments says so and stays where it was, instead of showing one environment and saving another.
- An environment that turns on with a program works again even when the one before it could not be applied to the taskbar.
- With another monitor below, the pointer over there no longer counts as touching the bottom edge, so a hidden dock stays hidden.
- Pomodoro: one and the same on every monitor, and a PC that slept through the end no longer replays missed phases or counts sleep as extra work.
- Pomodoro and Keep awake last the right time across a daylight saving change.
- When the Windows clock is set back, the dock keeps updating, the notice sound still plays, and a running stopwatch or timer survives a restart.
- Countdown: a date that has passed no longer says "it is today".
- Note: text is saved while you type, so a shutdown or an environment switch no longer loses it. To-do: a task typed without Enter is still there when you reopen the panel.
- Text snippets: saving an edit no longer overwrites another snippet when one was deleted on a second monitor.
- Scoreboard: Undo on one monitor keeps the points given on the other.
- File shelf: files on a drive that is unplugged stay on the shelf.
- Counter, scoreboard and draw: a long name is no longer cut in the middle of an emoji.
- A settings or environment file with an empty, unknown or broken value (day, time, color, list) no longer stops the settings from opening.
- A schedule that starts and ends at the same time lasts the whole day instead of never turning on.
- A number beyond the limit in a widget option goes to the limit instead of being thrown away, and turning a widget on keeps the ones a newer version added.
- Screen readers announce the sliders, lists and boxes of the settings by name.
- Brightness: many quick steps on a slow monitor end on the last value you asked for, and closing the panel right after a step no longer loses it.
- Sound panel: the list of outputs follows a device that is plugged in, removed or made the default while the panel is open.
- Batteries: a device that never answers no longer stops the next readings, and an unknown or impossible level is ignored instead of showing 0% or more than 100%.
- Clipboard history: a copy whose privacy mark cannot be read is left out.
- The picture that covers the taskbar while pins change no longer stays on screen when Windows refuses the capture.
- The Windows taskbar comes back after a forced shutdown in the middle of saving, and only windows hidden by WinDock are shown again.
- Changing pins no longer restarts Explorer for other signed-in users.
- Reading icon badges no longer holds the dock for a moment.
- Weather no longer shows hours that already passed, or an old rain notice, after hours without internet.
- Typing a letter in keyboard mode no longer fails when an item name starts with an emoji.
- Undoing a deleted environment no longer leaves the environment you picked after deleting it.
- Uninstaller: a program whose uninstaller is a script in a folder with spaces is really uninstalled, instead of being reported as done.
- The CS2 bomb timer goes away when the game closes with the bomb planted.
- Converting an image whose name has a `%d` in it reads and writes that exact file, and no longer replaces another picture.
- One Steam or Epic file that cannot be read no longer hides all the other games.
- The music widget no longer keeps the cover of the previous song when the player sends the new title first.
- The network widget no longer shows a huge peak when a VPN or an adapter connects.
- A cut or incomplete weather answer keeps the last forecast instead of failing.
- A widget panel taller than the screen now scrolls instead of going past the edge, also at high zoom and on a second monitor.
- An open Calendar panel now follows the turn of the day, and a PC clock that goes back no longer erases days of the Habits and Screen time widgets or stops the count.
- Undo after removing a pinned program or separator puts it back in the right place, and never twice, even if you changed other things meanwhile.
- The next environment change is shown correctly after the PC sleeps for whole hours.
- The dock no longer keeps old copies of its widgets in memory after a monitor is disconnected or a timer is removed.
- Uninstalling a portable program no longer offers a parent folder that only has a similar name: `Games\Solitaire\game.exe` offered the whole `Games` folder.
- An environment is only deleted after its backup copy is made. If the copy fails, nothing changes and a message says so.
- Cleanup no longer follows a folder link: files that a link inside the temporary folders points to were deleted. Links are now left alone.
- The weather no longer disappears when the service sends an hour without a condition.
- Steam games with quotes in the name show the full name.
- A schedule that crosses midnight, such as 22:00 to 02:00, now turns the environment on. It belongs to the day it starts.
- The unit converter reads numbers with thousands separators, such as 1.000,5 or 1,000.5.
- Pinning an open Chrome or Edge app (PWA) pins that app instead of the browser.
- More than one Chrome or Edge app (PWA) can be pinned; the second was refused as a repeat because both shortcuts open the same program (#3).
- The stopwatch and the timer keep their time when the dock or the PC restarts, and a timer that ended meanwhile warns once.
- The first right click on the tray icon opens its menu. It used to show nothing until the second click. The menu is now created on that click instead of at startup.
- The scroll bar of the panels can be seen in the light theme.
- A notice raised while WinDock is still starting is no longer lost.
- The sound, brightness and password sliders show their track in the light theme.
- Text boxes in the panels can be seen in the light themes, and the hint of the to-do panel is no longer cut.
- Win+1 to 9 could stop working until WinDock restarted when the dock was busy for a moment. The shortcut now runs on a thread of its own.
- Submenus in the dock menus did nothing when clicked, so the widget look menu could not be opened. They now open to the side.

## [0.7.1] - 2026-11-27

### Changed
- The widget list in the settings window is grouped by category (time and focus, day to day, system, tools, games), so a widget is easier to find.

### Fixed
- With two screens, the dock on the second screen came back over a full screen video or game as soon as you clicked on the main screen. Each dock now looks at the top window of its own screen, not only the focused one.

## [0.7.0] - 2026-11-12

### Added
- Welcome tour on the first start: an interactive window that adapts to your PC. It shows the apps it brought from your taskbar, the game launchers it found and the widgets to try, changes the theme, hover effect and icon size on the dock as you pick them, and ticks each task as you do it. Replay it from the tray menu.
- GOG, EA app, Ubisoft Connect and Battle.net: their games show in the program picker, and each launcher has a games widget like Steam and Epic.
- Peripherals battery widget: Bluetooth devices and Logitech mice and keyboards (through their receiver) with charge, charging state and a notice when one runs low.
- Quick settings panel: Wi-Fi, Bluetooth, night light, do not disturb, project and screen brightness, without opening the Windows settings.
- Claude sessions: the Claude widget panel lists the open Claude Code sessions with their state. You can opt in to a notice when one waits for you or finishes; that adds four hooks to the Claude Code settings.json and can be turned off in the same panel.
- Volume per app in the sound panel, plus the system sounds. Right-click an output to favorite it; double-clicking the volume icon swaps between favorites.
- Icon styles (original, plate, squircle, glass, monochrome, duotone, gray) and widget styles (colorful, match the dock, environment color, graphite).
- End process in the right-click menu of an app.
- RigDeck shortcuts can save the screen, position and size of a window.
- A dot on the icon of an app that asks for attention by flashing its taskbar button.
- An environment with nothing pinned shows a "+" tile that opens the settings.
- Report a problem in the tray menu opens a GitHub issue prefilled with your WinDock and Windows versions, screen sizes and language.

### Changed
- On the first run the apps of your taskbar go to Always pinned, so every environment shows them. They used to land in a single environment and the others looked empty.
- The welcome tour replaces the four-step tip that appeared on the dock.

## [0.6.0] - 2026-11-12

### Added
- RigDeck widget: PC controls and shortcuts that open apps on the monitor you pick, run commands, press keys or play sounds, alone or as a combo that does several things at once. A shortcut to a folder lists its files.
- Steam games and Epic games widgets, with the store logo, a search box and an Installed / All choice for Steam.
- Rearrange widgets by dragging them along the dock, or with Move left / Move right in their menu. The order is kept when you turn widgets on or off.
- Uninstaller widget: drop dock apps, shortcuts or files on it. Programs are found in the registry, the Store or Steam and uninstalled through a queue, then their leftovers go to the Recycle Bin.
- Converter widget: drop images, video, audio or documents on it and pick a format. FFmpeg, LibreOffice and pdftotext do the work in a queue with progress, and the copy lands next to the original.
- Shelf widget: drop files from any folder on it, then drag them all out at once or copy them to paste with Ctrl+V. The files stay where they are.
- Cleanup widget: scans the Recycle Bin, old temp files, dead shortcuts, crash dumps, browser and developer caches and old installers in Downloads, and cleans what you pick after a second click.

### Changed
- Faster start: the dock is on screen about 13% sooner. The settings window is built the first time it opens, and the icons of its lists load only then.
- Widgets that have a single size no longer offer Square or Wide.

### Fixed
- Moving a widget no longer resets a running timer or Pomodoro.
- A preset file that cannot be read and a failed taskbar cover are now written to error.log instead of being ignored.

## [0.5.0] - 2026-10-14

### Changed
- Widgets wake only when what they show changes: the clock on the minute, timers on the second, the countdown at midnight, notes and to-dos only when edited. While the dock is hidden by a fullscreen game or by auto-hide, nothing updates; timers still ring on time.
- Volume and microphone follow Windows events instead of being read every second, the battery follows power events, and the hidden taskbar is kept hidden by a window event instead of a check every second.
- The weather asks Open-Meteo every 10 minutes instead of every 9 seconds. Claude usage refreshes every minute.
- Music covers are decoded once per track, and the progress bar redraws the dock about once a second while a track plays.
- Less memory: no background garbage collection thread, and a smaller heap.

### Added
- The settings window shows how much memory and CPU WinDock is using.
- Drag a pinned icon sideways to move it, or up and away to remove it; an **Undo** shows for a few seconds after removing, from the drag or the menu.
- Drop files on an app icon to open them with that app; dropping on the glass still pins them.
- `Win+1..9` open the dock apps while the dock replaces the taskbar (`Win+Shift` for a new window).
- A short tour on the dock the first time it runs: environments, arranging icons, widget sizes, files and keys.
- WinDock tells when a new version is out (tray menu, **Dock** tab and a notice once), asking GitHub every few hours. It can be turned off and never downloads anything by itself.
- The environment card lists the size of each widget (default, square, wide, and the three music looks).
- The square note is a small post-it with its text.
- To-do widget: how many tasks are left and the next one, and a panel to add, check off, remove and clear tasks.
- Each widget is square or wide, picked with a right-click on the dock; the setting in the **Dock** tab is now the default for widgets not sized yet.
- Music has three wide looks: the cover, title, artist and progress of the track with play and pause; the same with previous and next, like PrimoDock; or everything over the cover blurred. The square one shows the progress under the cover.

### Fixed
- The Claude widget asked to sign in after the PC was off for a while, because the Claude Code sign-in expires in 8 hours and renews only while Claude Code runs. WinDock now renews it by itself, the same way Claude Code does.
- The weather said "offline" when Open-Meteo's daily limit was reached; it now says so and comes back on its own.
- Square Claude and weather widgets show a dash or fade when there is no fresh data, instead of empty rings.
- Dropping a file on an app that cannot open files (Store apps, games) no longer pins the file; the label says so.
- Clicking the dock again with one of its menus open opened the menu again instead of closing it.
- **Close window** did nothing on windows running as administrator (Task Manager, apps opened as admin).
- A dock menu stayed open after clicking somewhere else on the screen.
- A pinned Google Play Games shortcut (Clash of Clans) lights up when its game runs, and the Play Games window joins it instead of taking a second slot.

## [0.4.0] - 2026-10-13

### Added
- The dock shows on every screen by default, or on the one you pick in the **Dock** tab, and follows monitors as they are plugged in or out.
- When the Windows taskbar is out of sight (replaced, or set to hide automatically) the dock shows the Windows basics: Start, the internet status (Wi-Fi name and signal, Ethernet, no internet, offline), the volume, the battery with time left, the clock and calendar, the tray icons and show desktop.
- Sound control: scroll on the speaker to change the volume, middle-click to mute, click for a panel with the output device, a slider, the volume mixer and the sound settings.
- Claude usage widget: the 5-hour session and the 7-day week of your Claude plan, red from 90%, with a panel for the reset times, the weekly pace and a refresh, and a notice at 80% and 95%. It uses the sign-in Claude Code keeps on the PC and never renews or stores it.
- Music widget: what plays in Spotify, the browser or any player, with the cover, play and pause on the tile, and a panel with every player side by side (Spotify, each browser tab, any app), each with previous, play and next. The tile hides while nothing plays.
- Seven new dock themes next to Dark and Light: Midnight, Neon, Canarinho, Aqua, Sunset, Paper and Floating, each with its own border, corners and indicator color, picked from a list with a preview of each in the **Dock** tab.
- Weather widget: temperature and condition on the tile (blue by day, indigo at night), and a panel with feels like, high and low and the next hours. Type the city on the environment card or leave it empty to use the Windows location. Data from Open-Meteo, free and without an account.
- Network speed widget, note widget, and the Pomodoro counts the cycles done today.
- Start with Windows is on for new installs and sits in the **Dock** tab and in the dock menu too.
- Unread badges on dock icons, from the counts apps put on the Windows taskbar (WhatsApp, Teams, Mail) and from window titles that start with a count.
- The `^` button lists the apps with a tray icon, to open them or quit them without bringing back the Windows taskbar.
- Microphone: a button next to the sound to mute it, and a microphone widget.
- The sound panel lists every output device and switches the Windows default with one click, on the screen it was opened on.
- Compact widgets, on by default: each widget is a square the size of an icon; Claude shows two rings (session outside, week inside) and the note keeps its wide tile.
- The weather refreshes every 9 seconds while it is on the dock, just under the free Open-Meteo limit of 10,000 calls a day, and waits an hour if Open-Meteo says the limit was reached.
- Each screen can have its own dock, with the windows open on it and an environment of its own.

### Changed
- The tray, network, sound, microphone, battery and the clock sit together at the right end of the dock; network, sound, microphone and battery share one pill. Start stays at the left end.
- Shortcuts that start another exe (Discord) light up the pinned icon instead of adding a second one, and programs split over several exes with the same icon (Google Play Games) take one slot.
- The Claude widget asks again as soon as Claude Code renews its sign-in.
- The dock text uses the Windows font (Segoe UI Variable), a little larger in the clock, the date and the note.
- Widgets that are not on the dock (other environments, or the dock turned off) stop refreshing: no Claude or weather requests and no processor, memory or network sampling for them. A running Pomodoro or timer still rings on time.
- Icons that only come in small sizes (many games and older programs) fill their tile like the others, without the faint square frame Windows draws around them.
- The clock widget steps aside while the dock already shows the Windows clock.
- The environment dots left the dock; switch with the mouse wheel, `Ctrl+Alt+1..9` or the dock menu.
- The minutes of the timer and the period of the progress widget are remembered.
- Panels (folders, sound, Claude, music, note) share one look and close on Esc or a click outside.
- Needs Windows 10 version 2004 or newer, for the media controls.

## [0.3.0] - 2026-10-12

### Added
- WinDock draws its own dock: a glass bar with your apps, folders and widgets, and a Mac-style magnifying lens that grows the icon under the pointer from its base and pushes its neighbors. The effect (none, scale, magnify), the magnification, the lens width and the icon size are adjustable.
- Presets are now environments of the dock. Switching is instant: by schedule, with the mouse wheel over the dock, with the dots at its right end, or with `Ctrl+Alt+1..9`. The dock takes the color of the environment and shows its name for a moment.
- Open apps show a dot under their icon and a colored bar for the window in front; open apps that are not pinned show after a divider. Clicking opens, brings to front or minimizes; `Shift` or middle click opens a new window; `Ctrl` click shows the program in File Explorer. Running Steam and Epic games light up their pinned icon.
- Live window previews when the pointer rests on an open app, with a close button.
- Widgets per environment: clock, Pomodoro, stopwatch, timer, countdown, progress of the day, week, month or year, processor and memory activity, and battery. They keep running across environments and notify when a Pomodoro or timer ends.
- Folder stacks: a pinned folder opens as a grid of its newest files, Downloads shows a badge with the new ones, and files can be dragged out. The program picker has a **Folder...** button.
- Optional: replace the Windows taskbar. The taskbar hides and the dock gains Start, the clock and quick settings; the `^` button shows the taskbar for its tray icons.
- Optional: windows follow the environment. The windows of the previous environment are hidden on a switch and come back when you return.
- A watchdog process restores the taskbar and every hidden window if WinDock ends unexpectedly, and the next start cleans up if both were killed.
- Reserve screen space or hide the dock automatically; the dock steps aside for full screen games and videos; dark and light glass; choice of monitor; icons shrink to fit when there are too many.
- Right-click menus on the dock and on each app; files and programs dropped on the dock are pinned to the current environment.
- A **Dock** tab in the settings window, widget choices on each environment card, and `WinDock.exe --exit` to close a running instance cleanly.

### Changed
- Switching environments no longer rewrites the Windows taskbar or restarts Explorer. The old behavior is still available with **Also swap the Windows taskbar pins**.

## [0.2.1] - 2026-10-07

### Fixed
- Opening a pinned Epic Games or Steam game could open a File Explorer window ("Documents") instead of the game, mostly when the launcher was not running yet. Game shortcuts now open their link through `rundll32 url.dll,FileProtocolHandler`, which hands it straight to the launcher. Microsoft Store apps keep using the shell namespace. Presets pinned with the old shortcuts refresh themselves the next time they are applied.

## [0.2.0] - 2026-10-07

### Added
- The window, picker and tray menu are available in English and Portuguese. English is the default; EN/PT buttons at the top of the window and a tray submenu switch it on the fly and the choice is remembered. Starter presets are named in English.
- One-file, self-contained `WinDock.exe` for each release (no .NET install needed), with install steps, shortcuts and usage in both READMEs.
- Presets that are a list of programs, each shown with its real icon, written to the native taskbar by restarting the shell.
- Program picker: Start Menu apps with search and multi-select, or any `.exe`/`.lnk`; reorder and remove from the card.
- "Usar taskbar atual" copies what is pinned now, Store apps included.
- The picker lists Microsoft Store apps (WhatsApp, Calculator...), installed Steam games and installed Epic Games games, with category tabs. Each pin gets its own icon and app id, so games and Store apps group with their running window.
- Schedule per preset (weekday toggles and time slots), with automatic switching.
- Configuration window: apply, delete, rename, edit the schedule, create presets.
- Backup of the original taskbar before the first change, with a "Restaurar original" button.
- Tray icon with preset list, auto-switch toggle, notifications and start with Windows.
- Global hotkeys: `Ctrl+Alt+W` opens the window, `Ctrl+Alt+1..9` applies a preset.
- Four starter presets: Trabalho, Jogos, Estudos, Fim de semana.
- "Sempre fixos": programs that are pinned first in every preset.
- Opening WinDock a second time brings the existing window forward.
- CI runs the tests on `windows-2022` (Windows 10 era) and `windows-latest`.

### Changed
- Switching a preset is smoother: the shell restart is covered by pictures of the taskbar. WinDock remembers how each preset looked, so a preset used before shows up in about half a second and fades into the real taskbar once Windows has finished. The restart itself dropped from about 6 seconds to about 2, and it is skipped when the pins are already the requested ones.

- You can switch presets again right away. The app is free as soon as the shell has restarted instead of after the fade, a request made meanwhile is queued, and the taskbar picture on screen retargets to the newest preset instead of starting over.

### Fixed
- Listing the same program twice in a preset (even through different shortcuts) left blank icons on the taskbar, because Windows drops the duplicate entry but keeps a placeholder. Duplicates are now removed when a preset loads, refused when adding, and skipped when applying.
- The program picker no longer lists shortcuts from the Startup folder.
- Applying a preset no longer opens a File Explorer window.
- A schedule change that arrived while a switch was already running was skipped for good.
- Apply now rolls back to the previous taskbar if writing the new one fails, and always starts the shell again.
- The same program can no longer be added twice to a preset.
- Deleting a preset asks for confirmation.
