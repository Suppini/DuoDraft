# Suppinis Auto Accept Tool 1.15.0 · review build

**Pre-release source.** The download below and the files in dist remain on Stable 1.14.1. Build this branch for review only. Use a disposable Windows account to keep your normal profiles separate.

[Download the Windows app](https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/Suppinis-Auto-Accept-Tool.exe) · [Changelog](CHANGELOG.md)

[Windows checks](https://github.com/Suppini/DuoDraft/actions/workflows/verify.yml) · [Verification guide](Verification.md) · [Update channels](#updates)

A Windows desktop companion for queue acceptance, optional draft profiles and premade swaps. **New installations open paused.** Only Auto-Accept is selected. Champion slots start empty and manual swap handling is the default. Review your active profile in Overview before starting. Existing profiles keep their saved choices.

Save the single EXE in a writable folder and run it with .NET Framework 4.8. The app is unsigned. Respect Windows security warnings. Riot Games does not endorse this project. Automating client actions may result in account suspension.

![Fresh Support profile in dark mode](Draft.png)

## System diagnostics

Open **Settings → System diagnostics**. The panel shows the connection, number of available champions (including offline data), first problem in the editor, settings recovery on launch, last update check and last interrupted poll this session. It reads local state and does not issue extra client or update requests. An OK in the editor does not verify the account, role or live draft.

![System diagnostics with the client offline](Diagnostics.png)

**Export diagnostic report** saves the session report locally. Review it before sharing. The report separates editor validation from worker options, which may differ while automation is running.

## Getting started

1. On a fresh installation, choose a language. English (UK) is selected initially. English also applies if no valid preference is saved. Existing language choices are preserved. You can switch between English, German, Turkish, French, Spanish, Russian and Polish in Settings at any time.
2. Launch League and pick a profile in the left sidebar. The app starts paused. Use **+ New** for a profile with only Auto-Accept enabled. Tick **Copy current profile** to copy the selected settings, including the role filter. **Overview** shows your configured rules while paused and the running settings while active.
3. Review your settings and press **Start** when connected. The Auto-Accept switch controls match acceptance for the profile. Start and Pause control all automation.

The app saves confirmed changes locally. Ban and swap settings apply immediately to upcoming actions. Pause and start again to apply other changes to running actions. Switching profiles pauses automation. Changing the display language takes effect immediately and preserves your own text.

## Navigation

| Page | Controls |
| --- | --- |
| Draft | Picks, bans, two backups each, summoner spells |
| Queue | Auto-Accept delay and requeue after a dodge |
| Party & swaps | Current and previous premades, outgoing and incoming requests |
| Chat | Independent messages for champion select and the post-game lobby |
| Timing | Hover, lock-in, ban and swap delays for all profiles |
| Settings | Language, League folder, Windows sign-in and tray behaviour |
| Appearance | Six presets including dark mode, plus a custom palette |
| Updates | Stable or Beta, manual checks and release notes |
| Logs | 300 visible entries and a TXT export of up to 5,000 diagnostic events |


[Overview with sample settings](Overview.png)

The live champion list loads independently of client status and Auto-Accept. When it is slow, the app requests the owned roster and retries the full list in the background. Search remains available from bundled data. Picks and bans require a known champion ID from the client. A partial list may omit a preferred champion.

Short interruptions during polling trigger up to two fresh reads. A sustained outage pauses automation. A rejected or expired swap is logged and skipped. A short read failure preserves a previously verified draft for requeue and clears pending ban confirmation work. An empty draft cannot arm a restart. If a ready check, hover or pick times out, check the client manually. The app does not immediately repeat the uncertain action and remains available for the next match. If the configured champions are unavailable during an active turn, check the log or Windows notification and act manually. Notification visibility depends on Windows settings.

If a draft snapshot lacks a game ID, unique local slot, supported phase or valid action structure, the app holds draft actions until a valid snapshot arrives. Repeated swap failures stop automatic swap attempts for that draft after three consecutive failures. Other actions stay independent.

### Profiles and draft

The five standard profiles filter picks, bans, spells and outgoing swaps by assigned role. If the assigned role is missing or different, the app holds first-pick requests, role requests, duo offers, follow-ups and retries until the role matches. Incoming swap rules still apply. The Support profile skips these actions when you are assigned ADC. Practice mode ignores this filter. In a one-player draft without an assigned role, automation waits for practice confirmation. Missing mode data is checked again. Auto-Accept works across roles. New custom profiles cover all roles. Older custom profiles retain their saved filter. The [profile menu](Profiles.png) shows up to six entries. Scroll to reach the rest. Select a custom profile and use the pencil to rename it or the bin to delete it. Check the name before confirming. Deletion pauses automation and selects the next profile, or the previous one at the end of the list. Top, Jungle, Mid, ADC and Support are protected.

[Updates](UpdateChannels.png) shows highlights for the installed version in your selected language. Scroll inside the notes for longer releases. The full English changelog stays accessible below.

**Ban controls changed in 1.5.1.** With at least one target and automatic confirmation off, the app now preselects a ban and leaves confirmation to you. With automatic confirmation on, it requests a confirmed ban. To disable both, clear all three ban slots. Changes cannot undo an action already sent to League.

Empty pick or ban lists skip the corresponding action. For bans alone, create a custom profile, turn off Auto-Accept, choose a ban and enable automatic confirmation. Champion search works offline. The client supplies current data when connected. A champion can only occupy one slot in a profile.

D and F represent the left and right spell slots with default key bindings. Use ⇄ to swap them. Keep current leaves a slot unchanged. Duplicate spells are skipped.

### Party and swaps

Open the app before joining the queue. The client identifies up to four other lobby members automatically. They do not need this app. The count excludes you. Solo means a one-person lobby was observed. A dash indicates missing data.

![Example party lists with sample data](Party.png)

Last match shows the last observed group in this session after a game ends. It never authorises swaps. A dodged draft does not overwrite that list. Names are for display only. Matching uses the IDs provided by the client. If party membership is uncertain, requests stay manual. When all partners have unique matches, an anonymous sender in another slot can be classified as outside the party.

| Incoming policy | Behaviour |
| --- | --- |
| Manual | Handle all requests yourself. |
| Accept party · others manual | Accept role and pick order requests from identified premades. Champion trades remain manual. |
| Accept party · decline others | Also covers champion trades. Decline other slots once every premade is accounted for. A confirmed solo lobby has no premades, so this declines all incoming requests. |
| Decline all | Decline all three types, including requests from premades. |

To receive requests only, set **Outgoing request** to **Off** and **Incoming requests** to **Accept party · others manual**. This works even if a premade has first pick. These two settings apply independently and immediately. They cannot retract a request already sent. New profiles start with outgoing requests off. Existing choices are preserved. Client restrictions still apply.

**Request first pick** sends a request only if it moves you to an earlier pick round. Simultaneous picks are treated as one round. Role requests remain independent.

**Last pick for duo → first pick for me** requires one identifiable premade. When you pick in the final team round, including either slot in a simultaneous pair, and your partner picks in an earlier round, the app offers them your slot. It waits until the draft shows both players in the exchanged positions. A declined or unanswered offer does not trigger a follow-up. If first pick still gives you an earlier round, the app requests it. When you are outside the final round, the usual earlier-round rule applies. With no unique partner the mode sends nothing.

**Send a second request after** allows one retry per outgoing step after 5 seconds by default. Change the interval to 2–60 seconds or clear the checkbox. The same request must be available again with the same target and slots. A pending exchange blocks the retry. This setting and the requeue delay apply across profiles.

### Queue and Windows startup

![Queue settings](Queue.png)

Right-click the notification icon and select Start or Pause. Start uses the same checks as the main window. If it cannot start, the window opens so you can check the log.

Both options below start off.

- Under **Queue**, **Requeue after a dodge** offers Instant, 10 seconds, 20 seconds, 1 minute, 5 minutes, 10 minutes or a custom time up to 59:59. Existing minute settings carry over. Custom 00:00 means Instant. Off disables this feature. Only the party leader can use it. The app must observe the lobby and draft, then a direct return to the lobby or matchmaking with a confirmed dodge by someone outside the party. Instant leaves an already resumed search alone. With a positive delay the app cancels an immediately resumed search once to honour the delay. Pause cancels the countdown. Starting another search, changing party or queue, or a sustained connection loss cancels the restart. A restart needs fresh lobby, party, leadership and queue checks. Failed checks are reported in the activity log. A failed restart requires manual action.
- Under **Settings**, **Start minimised and paused at sign-in** registers this EXE for the current Windows user. Untick to remove the entry before moving or deleting the EXE. Right-click the tray icon to start automation after connecting.

### Chat

Each profile has two optional messages, up to 200 characters each. The first is for your team when champion select opens. The second is for the results lobby and may be visible to opponents. Neither writes to the in-game chat.

For post-game delivery the running app must observe champion select and the game in progress. It looks for a unique conversation matching the results for that game for up to 20 seconds. If the client omits the room ID or you leave the lobby early, delivery may be skipped. No other conversation is used as a fallback. There is no automatic retry after a send attempt.

### Appearance and logs

Minimised windows now stay on the Windows taskbar by default, including after upgrading. To use the notification area alone, enable **Hide from the taskbar when minimised** in Settings. Launching the EXE again signals the existing window to reopen.

Language, colours, delays, League folder and tray preferences apply across profiles. Choose an element and use a six-digit hex value, RGB sliders or number fields (0–255). Editing a preset overwrites the custom palette. Text colours adjust for contrast.

Choose Dark mode in the colour scheme list. The profile menu highlights the active profile with a check mark. The footer shows the game phase. Routine pause and start entries stay in Logs. Click a visible activity message to open Logs. Select rows and press Ctrl+C or use Copy all. Copied messages include the app version. Review names before sharing. Logs are never sent automatically.

### Sharing diagnostics

After an issue, open **Logs → Export** before quitting or updating. Choose where to save the UTF-8 TXT file and review it before sharing. Only the current session is kept in memory. The report retains the last 5,000 diagnostic events and counts omitted entries. Repeated polls are summarised through phase changes, slow calls and errors.

The report includes timestamps, app and runtime versions, automation settings, phase and role checks, swap and champion actions, queue decisions, update checks, error types and available HTTP status codes. It excludes chat bodies, profile and player names, local paths, raw client requests, tokens and exception messages. The on-screen clipboard copy is separate and can include names.

### Updates

![Updates with Stable selected](UpdateChannels.png)

**Stable** is selected by default. **Beta** also considers newer preview builds. If no newer preview exists, Beta follows Stable. Switching back changes future offers and never automatically downgrades the installed app.

Checks run at launch and every 15 minutes. Background checks are postponed during ready checks and champion select. On failure, intervals increase to 30, 60 and 120 minutes, resetting on success. Opening Updates reuses a result for one minute. **Check now** requests a fresh check and attempts to resolve the GitHub commit. Routine polling reads only the distribution manifest. Installation always requires a click. It is blocked during ready checks and champion select.

The digest comes from the same public GitHub branch as the EXE. Anyone with write access could change both. The digest does not establish publisher identity. Preferences and backups remain in %LOCALAPPDATA%\DuoLink. No GitHub account is required.

Starting with 1.13.0, local settings have a rolling desktop.json.bak and an additional desktop.json.before-update copy when installing a subsequent update. An invalid settings file is preserved as desktop.json.invalid when possible. The 1.14 helper restores the previous executable and settings if launch fails or the new process exits during the first ten seconds with an error or without signalling that the window appeared. It then tries to reopen the previous app. A running but unresponsive window is not forcibly closed. DuoDraft and DuoLink remain internal compatibility names for existing links, paths and older updaters.

## Building

Run [Build.ps1](Build.ps1) with PowerShell 7, Visual Studio Build Tools and .NET Framework 4.8 targeting pack on Windows. The [Windows workflow](.github/workflows/verify.yml) runs the tests before packaging an unsigned build and checksum. It cannot write to the distribution branch. Only an explicit release changes the in-app update.

For a preview, add an optional **beta** object with its own higher numeric **version** and **sha256** to dist/version.json alongside the stable fields. Publish its binary as dist/Suppinis-Auto-Accept-Tool-Beta.exe in the same commit. A later stable build should have a higher version. Leave the stable fields and stable EXEs unchanged until promotion.

[Automated checks](Tests.txt) use simulated League data. See the [verification guide](Verification.md) for what the Windows test covers and what still requires live testing.

## Compatibility and artwork

Keep the legacy DuoLink paths for existing updaters. Publish both EXE names and the new digest together on the duolink branch. Portraits.bin contains resized champion and spell images from [Riot Data Dragon 16.24.1](https://ddragon.leagueoflegends.com/cdn/16.24.1/data/en_US/champion.json). Artwork © Riot Games. This project is independent of Riot Games.
