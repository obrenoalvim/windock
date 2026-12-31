# TODO IMPROVEMENTS

> Last updated: 2026-12-30

## Pending Changes

### Real blur behind the glass
- **Category:** UI-UX
- **Flagged by:** UI
- **What:** The bar is a translucent gradient, not acrylic. Acrylic via `SetWindowCompositionAttribute` blurs the whole window rectangle, including the headroom the lens uses above the bar, so it needs a second window sized to the bar.
- **Where:** `src/WinDock/Views/DockWindow.xaml.cs`
- **Why:** Closer to the Mac and to the "barra de vidro" look of the references.
- **Risk:** Undocumented API; must follow the bar width while the lens animates.
- **Effort:** Medium

### More widgets from PrimoDock
- **Category:** Feature
- **Flagged by:** PO, UX
- **Source:** https://dock.oprimo.dev/
- **What:** Still missing: the world clock has no analog face (`WidgetSpec.WorldClock` in `ViewModels/Widgets.cs`), the calendar shows national holidays but no events from Outlook or Google, there is no favorite sites widget (the web apps in `ViewModels/WebApps.cs` are pins, not a widget), and there are no GitHub PRs waiting for review.
- **Where:** `src/WinDock/ViewModels/Widgets.cs`, `Views/CalendarPanel.cs`
- **Why:** PrimoDock lists 31 widgets; WinDock has 56 (`WidgetSpec.Kinds`).
- **Risk:** Calendar events need Outlook or Google access.
- **Effort:** Medium each

### Tray icons inside the dock
- **Category:** Feature
- **Flagged by:** UX
- **What:** The `^` panel lists the tray apps (open or quit) from `NotifyIconSettings`, but not their real icons, menus or state (Wi-Fi of a VPN, a sync spinner). Re-hosting them needs the notification area UI Automation tree (Windows 11) or the toolbar of `TrayNotifyWnd` (Windows 10).
- **Where:** `src/WinDock/ViewModels/DockTiles.cs` (`SystemTile`)
- **Why:** One less trip to the hidden taskbar.
- **Risk:** Fragile across Windows builds.
- **Effort:** High

### Tell when something went wrong
- **Category:** UX
- **Flagged by:** Dev Sr, UX, Engenheiro de Software
- **What:** `App.OnCrash` already writes `error.log` and shows one notice per session (`crashNoticed`) that points to the tray's "Report a problem". Still missing: the notice does not link to the log, and the tray menu has no "Open log folder".
- **Where:** `App.xaml.cs`, `Services/TrayService.cs`
- **Why:** The user still has to find `error.log` by hand to report a failure.
- **Risk:** A loop of errors must not flood notices (already guarded by one notice per session).
- **Effort:** Low

### Verify on a real Windows 10 machine
- **Category:** Test
- **Flagged by:** QA, Engenheiro de Software
- **What:** The synthesized pin entries (Favorites, FavoritesResolve, .lnk files) were validated against the real shell on Windows 11 only. Windows 10 uses the same registry key and folder, and CI runs the unit tests on `windows-2022`, but nobody has applied a preset on Windows 10 yet.
- **Where:** `src/WinDock/Services/TaskbarBlob.cs`, `PinBuilder.cs`
- **Why:** Confirms the Windows 10 claim in the README before a release.
- **Risk:** If Windows 10 rejects an entry it silently drops that pin. "Restaurar original" recovers the previous taskbar.
- **Effort:** Low

### Pin without restarting explorer
- **Category:** Feature
- **Flagged by:** UX, Dev Sr
- **What:** Only matters for the optional taskbar mode now (the dock switches without touching Explorer). Apply in that mode restarts `explorer.exe`, which closes open File Explorer windows and blinks the desktop icons. The `IPinnedList3` COM interface (`CLSID {90AA3A4E-1CBA-4233-B8BB-535773D48449}`) can pin and unpin live, but Windows 11 24H2 and later accept `Modify` without error and pin nothing (checked on build 26200; unpinning may still work). A hybrid is possible: unpin live and restart only when pins must be added, on Windows 10 and 11 before 24H2 pin live as well.
- **Where:** `src/WinDock/Services/TaskbarService.cs`
- **Why:** Switching would be instant and would not touch open windows.
- **Risk:** Undocumented interface that changes between Windows builds.
- **Effort:** High

### Code signing for the release zip
- **Category:** Dependency
- **Flagged by:** Engenheiro de Software
- **What:** The unsigned exe will trigger SmartScreen, and an app that kills and restarts `explorer.exe` is the kind of thing antivirus flags.
- **Why:** Trust on first run.
- **Risk:** Needs a certificate, which costs money.
- **Effort:** Medium
