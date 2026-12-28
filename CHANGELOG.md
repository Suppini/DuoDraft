# Suppinis Auto Accept Tool · Changelog

[Download and instructions](README.md) · [Current source](src/)

The Windows app ships from the duolink branch. Earlier versions were called DuoLink. League inputs in automated checks are simulated. Windows release builds and their verification runs are linked below.

## 1.15.4 Beta · 28 December 2026

- [Beta source](https://github.com/Suppini/DuoDraft/tree/7c3c909476e81bdeb25d4bcf357ea990fc63d99d). Stable stays at 1.15.0.
- Isolate phase reads from other client requests, discard failed connections and record timing details for slow replies.
- Poll less often while idle. Recheck a slow idle reply immediately so a fast transition straight to ReadyCheck can be handled without waiting for another idle interval.
- [Windows verification](https://github.com/Suppini/DuoDraft/actions/runs/52328365290) passed 817 checks, including one accept on the first observed ReadyCheck after skipping Lobby and Matchmaking. Upgrade and rollback preserved settings. League was simulated. Sustained outages can still pause automation.

## 1.15.3 Beta · 28 December 2026

- [Beta source](https://github.com/Suppini/DuoDraft/tree/36441c4f6666573f2f9c71028dbcc48602f85c5d). Allow 4.5 seconds for phase reads and retry an isolated timeout quietly. No automatic actions run while the phase is unknown.

## 1.15.2 Beta · 28 December 2026

- [Beta source](https://github.com/Suppini/DuoDraft/tree/768a1ce073cf280877b677c3850cb17627728b39). Stable stays at 1.15.0.
- While paused, the worker waits five seconds between successful phase reads. Party, champion, ready check and draft processing resume on Start after a fresh phase read. The previous party display may clear on pause. Connection recovery retries remain enabled.
- Minimise to run in the background. Closing the window exits. Diagnostics now record minimisation and restore commands.
- [Windows verification](https://github.com/Suppini/DuoDraft/actions/runs/52316349233) passed 808 checks with simulated League data, including paused polling, immediate wake, minimising while active and window restoration. Upgrade from 1.15.0 and rollback preserved settings. Live client stability and the reported unexpected exit remain unverified.
- Unsigned beta executable, SHA-256 `1b4dc01bbd197439a95961a775accb7e1d35c93c3ae8524532b2b4a495287bff`.

## 1.15.1 Beta · 26 December 2026

- [Beta source](https://github.com/Suppini/DuoDraft/tree/146b8dd36083de7bc8423336012e038253b2b67d). Stable remains on 1.15.0. Choose Beta in Updates to try the connection changes. Returning to Stable does not downgrade the installed app.
- Check the local League status before loading the catalog. A paused client in the None phase uses the bundled champion list. Asset requests use a separate connection group and skip bundled portraits.
- Allow 4.5 seconds for initial and recovery status reads. Regular status reads and action timeouts remain at 1.8 seconds. Report a restored connection without automatically resuming a paused session.
- [Windows verification](https://github.com/Suppini/DuoDraft/actions/runs/51919433653) passed 803 checks, including simulated timeouts, replacement from 1.15.0 and rollback with settings preserved. The real League connection and in-app download click remain unverified.
- Unsigned beta executable, SHA-256 `6b30ad766c7fbe4ee0f081d0864d0211dad921dc1b294ad7833c700af732f98a`.

## 1.15.0 · 25 December 2026

- Fixed a regression in 1.14.1 that left solo Classic custom drafts waiting for practice mode. Known non-practice modes now use the normal role filter. Unknown modes wait for fresh data. Roleless solo drafts cannot restart matchmaking.
- A ban timeout is reported as unconfirmed. Verify the ban in the client. No automatic retry is sent.
- System diagnostics identifies the bundled champion list until the client supplies data.

- Added local system diagnostics in Settings and direct access to the session report in all seven languages.
- Shared the editor checks with Start. The diagnostic report includes a reason code, startup recovery state, last interruption time and update check state.
- Keep the known-good backup through the first save after settings recovery. Record successful reconnects after a complete poll.
- Reject inconsistent translation placeholder counts. Test a future update relative to the installed version and explicitly reject an older offer.
- No changes to Instant timing, optional chat or second swap requests.
- 796 checks per run, three local runs and [Windows verification](https://github.com/Suppini/DuoDraft/actions/runs/51796290473). The replacement from 1.14.1 and recovery after an induced failure preserved the test profile. League responses were simulated. Live play and the in-app download click remain unverified.
- Unsigned Windows executable, SHA-256 `5024b10050f924968735c6d5ee1ca1c453b46688a5beb9cf4cf71b76b0192c11`.

## 1.14.1 · 25 December 2026

- A short read timeout or an empty champion select response now preserves a previously verified draft. Before restarting the search after another player's dodge, the app checks the party, queue and leader again. The log explains cancellations.
- A timeout during Auto-Accept, hover or pick leaves automation available for the next opportunity. Check the current action in League before intervening. The app avoids resending an uncertain action.
- Solo drafts with no assigned role check again for practice mode when the first response is incomplete. Requeue stays blocked while the mode is unknown.
- The swap summary handles legacy and invalid policy values. Action handling uses explicit types. Instant timing, optional chat and second swap requests remain available.
- 727 checks per run (+44), three local runs and [Windows verification](https://github.com/Suppini/DuoDraft/actions/runs/51790436432). The Windows harness tested the upgrade from 1.14.0 and recovery of the previous executable and settings after a simulated startup failure. League was simulated. The download button and live matches were not tested.
- Unsigned Windows executable, SHA-256 `266f9dbaf224350b98d4ad4ead7286c6d0542a453064e2a42c02f42883d54cd4`.

## 1.14.0 · 25 December 2026

### Changes for players

- [Fresh profiles](Draft.png) start with only Auto-Accept selected. Start is still required. Picks and bans are empty, incoming swaps are manual and outgoing swaps are off. Existing profiles, instant actions and custom delays are preserved.
- [Update channels](UpdateChannels.png) default to Stable. Beta is optional and follows Stable when no newer preview exists. Installation remains manual.
- Automatic checks run at launch and every 15 minutes. Checks wait during ready checks and draft, back off after failures, and reuse recent results when reopening Updates. Check now remains available.
- Incomplete or ambiguous draft snapshots suspend draft actions until the data is valid again. Three consecutive unsuccessful swap sends suspend further swaps for the draft.
- The replacement helper backs up settings and can restore them together with the old EXE and reopen it if the new version fails at startup.

### Internal changes and verification

- Separated local client access, settings storage, catalog loading, draft processing, chat and update scheduling. Added translation and diagnostic privacy checks.
- [Windows verification](https://github.com/Suppini/DuoDraft/actions/runs/51787619263) includes 683 checks and exercises a staged upgrade from the released 1.13.1 EXE and a deliberately failed launch. The runner verified window titles, executable digests and byte-for-byte preservation of test settings. Three local runs passed the [same suite](Tests.txt).
- The Windows harness starts at the updater handoff. The in-app download click, physical displays and live League matches remain [manual checks](Verification.md).
- Unsigned Windows SHA-256 `ee867c3d49dee8ccaff214fcd6e8d5751e50430fcebef84e3dbb285d235d0ba1`.

## 1.13.1 · 25 December 2026

- Moved champion loading off the client polling thread. A slow catalog no longer blocks connection status or Auto-Accept. An exception now reaches the owned-champion fallback. The full catalog is retried in the background without replacing bundled search with a partial roster.
- Added the product name to Windows assembly metadata. New updates request Suppinis-Auto-Accept-Tool.exe. DuoLink.exe remains available for previous versions.
- [Windows build](https://github.com/Suppini/DuoDraft/actions/runs/51784373233) and two local runs passed [644 checks](Tests.txt) each, including a stalled catalog, fallback and recovery with a single ready-check acceptance. Simulated League data only.
- Unsigned EXE SHA-256 `a07cbd814112a4896a7e0764ed52cc0aa3a25e5817ff28a183309d8e9cca745a`.

## 1.13.0 · 25 December 2026

- Brief read failures during polling now trigger up to two state checks. Persistent failures pause automation. Failed swap requests are logged without stopping unrelated actions. No blind resend on timeout.
- Added [Overview](Overview.png), optional profile copying in **+ New**, themed dropdown arrows, connection colours and a first-launch risk notice. Live overview shows the running settings. The existing autofill guard remains enabled.
- Added a one-time manual pick or ban reminder when no configured choice can be used during an active turn. No arbitrary champion is selected.
- Added rolling settings backups and invalid-file recovery, localised updater failure messages, a settings snapshot before future updates and rollback on early non-zero process exit.
- Split polling and draft handling, added named modes, delay diagnostics and cancellation on shutdown. Kept the existing update URLs and settings directory for compatibility.
- [Windows build and checks](https://github.com/Suppini/DuoDraft/actions/runs/51782896948) and two local Mono runs passed all [640 checks](Tests.txt) each with simulated League data. No live match or full Windows update cycle was tested.
- Both download names contain the same unsigned Windows build from that run. SHA-256 `1d0b51cfe9e6d73f110be4bbc317d5ee3607fb501d1aa0544e7a2f4b14be5d80`.

## 1.12.0 · 25 December 2026

- [Profiles](Profiles.png) now shows up to six entries with scrolling for longer lists. Dots identify standard roles and diamonds identify custom profiles.
- Select a custom profile to rename or delete it. Deletion requires confirmation and defaults to Cancel. The five standard roles are protected. Confirming pauses automation and selects a neighbouring profile.
- [Updates](PatchNotes.png) now shows localised release highlights in all seven languages. Long notes scroll independently so the full changelog remains accessible.
- Two local runs passed all [622 checks](Tests.txt) each, including a 28-profile list, protected roles, deletion and reload, and long release notes. Tested with Mono and simulated client data. Native Windows and live League behaviour remain unverified.

## 1.11.6 · 25 December 2026

[Local checks](Tests.txt)

- Show a neutral waiting status when the client is closed. Keep connection loss and permission errors visible.
- In strict party mode, decline requests from anonymous slots once all premades are uniquely mapped elsewhere. A known solo lobby has no premades. Unknown groups remain manual. The manual-outsiders policy leaves outside requests alone.
- Recognise both slots in the last simultaneous team pick round for duo offers. Still require one identifiable partner in an earlier round and confirmed seat movement before the first-pick follow-up.
- Retain the observed lobby on a transient ready-check read error. Added translated notices for unresolved senders and missing duo data.

## 1.11.5 · 24 December 2026

[Local checks](Tests.txt) · [Update panel](Updates.png)

- Removed the update checkbox and its interval label. The app checks at startup and every 60 seconds, even if an earlier version had background checks disabled.
- Kept the manual check button, the check on opening Updates, and click-to-install behaviour.

## 1.11.4 · 24 December 2026

[Local checks](Tests.txt)

- Fixed a stale response observed after publishing 1.11.3. Manual and on-open checks resolve the branch through GitHub’s API and retrieve the manifest and executable from the same commit.
- Background checks still run every 60 seconds. They alternate between revision and branch lookups to conserve API requests. A manual check during a background check is queued.
- Retained branch fallback and SHA-256 verification. Older branch responses cannot replace a newer revision-based offer.

## 1.11.3 · 24 December 2026

[Local checks](Tests.txt) · [Update panel](Updates.png)

- Reduced the optional background check interval from five minutes to 60 seconds. Opening Updates also triggers a check. Concurrent requests are coalesced.
- Added a unique query to version checks and keyed executable downloads by the expected SHA-256 digest. Verification and manual installation remain in place.
- Show installed and online versions separately, with the time of the check. On failure, show offline and clear the online version display.
- Updated all seven languages. Native Windows installation remains unverified.

## 1.11.2 · 24 December 2026

[Local checks](Tests.txt) · [Version and SHA-256](dist/version.json)

- Fixed an autofill bug where a lane-specific profile could send a first-pick request despite its role filter. Check the assigned lane before each outgoing swap, including role swaps, duo offers, follow-ups and retries. Wait for a matching role if the client has not reported one yet.
- Log when the role filter blocks outgoing requests. Suppress the configured auto-ban announcement while off-role.
- Incoming swap preferences, queue acceptance and unrestricted custom profiles keep their previous behaviour.
- Added a simulated mid-lane assignment with a Support profile and coverage for other lanes, missing roles, retries and role changes.

## 1.11.1 · 24 December 2026

[Local checks](Tests.txt) · [Focused dropdown](Selection.png)

- Removed the system-blue selection fill from standard dropdowns. A thin focus indicator keeps the closed field readable. Open lists use the active theme's selection colour.
- Preserved the existing profile and summoner spell renderers. No changes to automation or stored preferences.
- Checked keyboard navigation and selection colours under Mono. Native Windows rendering remains unverified.

## 1.11.0 · 24 December 2026

[560 local checks](Tests.txt) · [Draft](Draft.png) · [Queue](Queue.png) · [Party](Party.png)

- Reorganised navigation into five gameplay pages and four app pages. Profile selection, Auto-Accept and Start/Pause remain accessible throughout.
- Grouped the match acceptance delay and dodge timer under Queue. Moved Windows startup next to minimisation in Settings. Update checks and the changelog now have their own page.
- Placed retry controls below outgoing swaps, separated draft and swap delays, and aligned the chat fields, colour editor and log actions. Existing automation rules and saved values are unchanged.
- Checked all seven languages and ran the full simulated suite at 1280×720 and 1600×1000 under Mono. Verified executable startup with an existing profile. Native Windows and live League behaviour remain unverified.

## 1.10.0 · 24 December 2026

[556 local checks](Tests.txt) · [Version and SHA-256](dist/version.json)

- Added Instant, 10 s and 20 s to requeue settings. Custom delays now use minutes and seconds up to 59:59. Existing minute values are preserved. Instant keeps an automatically resumed search running.
- Added Logs → Export for the last 5,000 diagnostic events in this session. The TXT file includes timing, phase changes, settings, actions, client errors and update checks. No chat bodies, profile names, player names or credentials are included. Export before closing the app.
- Updated all seven languages. Two full local test runs passed at 1280×720 and 1600×1000 under Mono. Verified startup with an existing profile and simulated queue transitions. Live League and the native Windows save dialog remain unverified.

## 1.9.0 · 24 December 2026

[532 local checks](Tests.txt) · [Version and SHA-256](dist/version.json) · [Party settings](Party.png)

- Replaced the fixed Pause command in the tray with Start or Pause according to the current state. A failed start brings the window back for troubleshooting.
- Clarified outgoing pick order, role and duo choices in all seven languages. Existing choices keep their meaning.
- Added one optional retry per outgoing swap step after 5 seconds by default, adjustable from 2 to 60 seconds. The client must offer the same exchange again. Incoming requests remain independent.
- Added an opt-in requeue timer for party leaders after a confirmed dodge outside the party. Choose 1, 5, 10 or a custom 1–59 minutes. An immediately resumed search is stopped for the delay. Pause cancels the timer.
- Added optional minimised, paused startup at Windows sign-in for the current user.
- Passed two local runs under Mono at 1280×720 and 1600×1000 with simulated client data. Checked the release executable with an existing profile. Windows sign-in and live League behaviour remain unverified.

## 1.8.0 · 24 December 2026

[481 local checks](Tests.txt) · [Version and SHA-256](dist/version.json) · [Party settings](Party.png)

- Added the optional Duo last → then first pick mode. A follow-up waits for confirmation that the two players actually exchanged slots. An ambiguous premade selection sends no request.
- Skip pick order requests within the same pick round. Role swaps remain independent.
- Keep minimised windows on the taskbar by default. Previous tray-only preferences are reset once. The new tray-only option remains available in Settings.
- Launching the app again asks the original window to reopen instead of showing an already-running dialog.
- Updated seven languages. Completed two local runs with simulated client data under Mono. Native Windows activation and live League behaviour remain unverified.

## 1.7.1 · 23 December 2026

[458 local checks and release files](https://github.com/Suppini/DuoDraft/tree/b349df72cd0b46845a8d838ebc76aa6a665dc053)

- Fixed an issue where switching outgoing requests off during automation saved the new value but left the previous request mode running.
- Apply incoming and outgoing swap changes immediately without resetting the draft. Reject disabled, invalid or mismatched outgoing requests before sending. Default to off for new settings.
- Log both policies at start and when changed. Existing profiles keep their saved choices.
- Reproduced the 1.7.0 mismatch and verified the fix under Mono with simulated League data. Native Windows and live League behaviour remain unverified.

## 1.7.0 · 22 December 2026

[438 local checks and release files](https://github.com/Suppini/DuoDraft/tree/438dfa2c0e422e0549ecb54d334db017ea564a55)

- Extended party matching from one partner to four. Party policies now cover each identified premade, including multiple pending requests. Manual and decline-all settings are unchanged.
- Added separate current and previous party lists and counts. History is session-only and cannot grant swap permissions.
- Added larger profile cards and a check mark for the selected profile.
- Fixed the overlap hiding the blue channel label. Dark mode remains in the colour scheme menu. Removed its shortcut and disabled help popups.
- Updated all seven languages. Completed two final runs of 438 checks at 1280 × 720 and 1600 × 1000 with a simulated client under Mono. Verified release startup with saved settings. Live League and native Windows behaviour still need confirmation.

## 1.6.2 · 22 December 2026

[373 local checks and release files](https://github.com/Suppini/DuoDraft/tree/5beed21c4314c2d31f29328d605383114087c43a)

- Replaced inline help with localised tooltips for navigation, draft, chat, duo detection, timing and log controls.
- Translated game phases, role names in status messages and update controls. Reviewed wording in all seven languages.
- Kept routine pause and start entries in Logs while leaving errors visible in the footer.
- No changes to the draft engine, queue acceptance or swap decisions.
- Checked all seven pages in all seven languages and launched the release executable with a saved German profile under Mono. Native Windows and live League testing remain outstanding.

## 1.6.1 · 22 December 2026

- Fixed a startup crash in 1.6.0 caused by incompatible string method overloads. Rebuilt both Windows downloads against the Microsoft .NET Framework 4.8 reference assemblies.
- If the previous version cannot open, download the new EXE directly. No settings reset is required.
- Verified 195 local checks and launched the release executable with a saved German profile under Mono. Native Windows startup and the full Windows updater restart still need confirmation.

## 1.6.0 · 22 December 2026

[195 local checks and release files](https://github.com/Suppini/DuoDraft/tree/1e2c64ee6ee48fcf304df0d87421f9104b53a24f)

- Added an optional post-game lobby message with its own switch and text per profile. Existing champion select messages are retained. Results must match the game and a single chat room. Post-game delivery has only been tested with simulated data.
- Dark Mode now uses near-black backgrounds and neutral grey panels. Other palettes and saved custom colours are unchanged.
- English is the default when no valid language is saved. Existing selections are respected.
- Localised the release summary in seven languages and removed the language suffix from the changelog button. Full release notes remain in English.
- Renamed the current duo heading to “Your duo”.

## 1.5.1 · 22 December 2026

[179 local checks and release files](https://github.com/Suppini/DuoDraft/tree/f63b3622bef69c7cdd233dad35c53842acf4c32c)

### Changed

- With automatic confirmation off, a configured ban now preselects the champion without confirming. Clear all three slots to disable ban actions. The old checkbox behaviour that skipped preselection has been removed.
- The ban list and confirmation setting apply to upcoming actions without restarting the current draft. They cannot reverse an already submitted ban. Other edits still require Pause and Start.

### Fixed and investigated

- Recognise the local active ban independently of the pick pool. In the dedicated BAN phase, a missing progress flag can be handled without treating an explicitly inactive action as active.
- Log the effective mode, ban targets and detected ban action. If pick time arrives without an observed active ban, record the available action state for troubleshooting.
- Simulated Malphite preselection and confirmation passed. The original missing live ban with confirmation enabled has no conclusive diagnosis from the 1.5.0 log.

## 1.5.0 · 22 December 2026

[169 local checks](https://github.com/Suppini/DuoDraft/blob/706bf69eaa92f10c959a574f7ea18d3da00b2b08/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/706bf69eaa92f10c959a574f7ea18d3da00b2b08/dist/version.json) · [Example](https://github.com/Suppini/DuoDraft/blob/706bf69eaa92f10c959a574f7ea18d3da00b2b08/Draft.png)

### Added

- First-launch language picker with English (UK) selected for new installs. Existing installations without a language preference keep German.
- Switch between German, English, Turkish, French, Spanish, Russian and Polish in Settings. The choice applies immediately across profiles and persists on restart.
- Localised release summary in Settings with a link to this English changelog.

### Changed

- A larger clickable switch replaces the small Auto-Accept checkbox. Start and Pause still control all automation.
- Session logs can be displayed in the new language after switching. Profile names, chat messages and champion selections are preserved.
- Project instructions, portrait notes and all earlier release notes are now in English.

## 1.4.0 · 22 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/3ea7e0ac25a1de19f086068d47096d7e07438ddf) · [Changes](https://github.com/Suppini/DuoDraft/commit/3ea7e0ac25a1de19f086068d47096d7e07438ddf) · [152 local checks](https://github.com/Suppini/DuoDraft/blob/3ea7e0ac25a1de19f086068d47096d7e07438ddf/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/3ea7e0ac25a1de19f086068d47096d7e07438ddf/dist/version.json)

### Added

- An icon sidebar separates seven pages. Profile, Auto-Accept, Start/Pause and connection status stay visible when changing pages.
- A 1000 × 754 content area with a compact 658-pixel height on shorter screens.
- Dedicated Duo & swaps, Chat and Timing pages. Chat now shows a character counter.

### Changed and removed

- Champion fields grew from 32 to 46 pixels high. Suggestions, portraits and buttons gained more space. D and F remain on Draft.
- The sidebar replaced the horizontal tabs. The permanent update bar moved to Settings. Update now remains available across pages when a new version is offered. Profiles and game actions stayed unchanged.

## 1.3.0 · 21 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/cff6202bf781f86ee783e2394c8d3a53388361af) · [Changes](https://github.com/Suppini/DuoDraft/commit/cff6202bf781f86ee783e2394c8d3a53388361af) · [140 local checks](https://github.com/Suppini/DuoDraft/blob/cff6202bf781f86ee783e2394c8d3a53388361af/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/cff6202bf781f86ee783e2394c8d3a53388361af/dist/version.json)

### Added

- Logs keeps 300 session messages. Copy selected rows with Ctrl+C or a button, or copy all with the app version. Click the latest message to open Logs.
- Repeated connection errors are grouped. Added a dark charcoal theme and editable RGB values clamped to 0–255.

### Changed and removed

- A single profile menu replaced the row of profiles. Auto-Accept remains accessible on every page.
- D, F, the spell swap button and duo status moved to Draft. Chat moved to Settings.
- Standard profiles now use their named role even if the old role selection differed. Custom profiles retain saved filters. Removed the separate main-role selector, Duo & Chat tab and hex instructions.
- Disabled secondary roles. Saved secondary data remains local and no longer affects picks, bans or spells.

## 1.2.0 · 21 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/3e1d1625e0a425a8e76ca703ee78b4445c87ec59) · [Changes](https://github.com/Suppini/DuoDraft/commit/3e1d1625e0a425a8e76ca703ee78b4445c87ec59) · [130 local checks](https://github.com/Suppini/DuoDraft/blob/3e1d1625e0a425a8e76ca703ee78b4445c87ec59/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/3e1d1625e0a425a8e76ca703ee78b4445c87ec59/dist/version.json)

### Added

- Five role profiles and custom names. New custom profiles enable Auto-Accept alone.
- Embedded 173 offline portraits and nine spell icons. Added D and F labels and a swap button.
- Appearance presets for Classic, Spirit Blossom, Black Rose, Winterblessed and Elderwood. Added a custom palette with hex input, RGB sliders, colour preview and automatic text contrast.
- Two new policies for role, pick order and champion swaps. Accept duo and decline others leaves ambiguous requests manual. Decline all includes the duo.

### Changed and removed

- Renamed DuoLink to Suppinis Auto Accept Tool and retained the original update path. Existing settings migrate to the corresponding profile.
- Fixed offline search and allowed other actions to run when pick or ban lists are empty.
- Confirmed edits save automatically. Pause and start again to apply changes. Switching profiles pauses the app.
- Paused and Active replaced preview terminology. Removed simulated actions from the paused log and the Save preview button.

## 1.1.0 · 21 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/84ea336e1675aac00e8e98aaebea691a72f6efc3) · [Changes](https://github.com/Suppini/DuoDraft/commit/84ea336e1675aac00e8e98aaebea691a72f6efc3) · [102 local checks](https://github.com/Suppini/DuoDraft/blob/84ea336e1675aac00e8e98aaebea691a72f6efc3/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/84ea336e1675aac00e8e98aaebea691a72f6efc3/dist/version.json)

### Added

- All nine fields opened dark portrait suggestions on click or typing. Search tolerated typos, spaces and missing apostrophes. Arrow keys navigated results. Enter or click confirmed, Esc cancelled and × cleared the slot.
- The update bar appeared on every page. Automatic checks ran at launch and every five minutes, even in the tray. Check now ran a single check.
- Update now installed an offered update in one click, saved settings and restarted in preview. Ready checks and drafts blocked installation.

### Changed and removed

- Added tab descriptions and renamed Timing & folder to Settings. Enforced unique champions across picks, bans and secondary picks. Existing duplicates retained only their first occurrence.
- Filtered 88 same-name variants that could overwrite regular IDs. Of these, 80 had different portraits. [Full comparison](Portraits.md)
- Replaced white autocomplete lists and the old Updates button. Checking for updates no longer required pausing.

### Known issue

Launching with League closed left suggestions empty until the client supplied data. Fixed in 1.2.0.

## 1.0.2 · 21 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/5fa94523ad853fc67f847a3d5283cb2325f86f6b) · [Changes](https://github.com/Suppini/DuoDraft/commit/5fa94523ad853fc67f847a3d5283cb2325f86f6b) · [79 local checks](https://github.com/Suppini/DuoDraft/blob/5fa94523ad853fc67f847a3d5283cb2325f86f6b/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/5fa94523ad853fc67f847a3d5283cb2325f86f6b/dist/version.json)

### Added

- Loaded portraits from the local client in the background and displayed them in lists and selected fields.
- Duo & Chat showed the current duo and the previous match partner, with display-name lookup. The previous partner was for display only.

### Fixed

- A missing ban list now triggers an alternate lookup. If both lists are missing, draft data guides the attempt and the client performs final validation.
- A preselected ban gets one confirmation retry if the target and action still match. Team hovers, occupied picks and different manual bans are protected.
- Logs distinguish attempts from confirmed picks and bans. No standalone feature was removed.

## 1.0.1 · 21 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/39a96220004882c3a42fc9ae382c359fe730f3fe) · [Changes](https://github.com/Suppini/DuoDraft/commit/39a96220004882c3a42fc9ae382c359fe730f3fe) · [64 local checks](https://github.com/Suppini/DuoDraft/blob/39a96220004882c3a42fc9ae382c359fe730f3fe/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/39a96220004882c3a42fc9ae382c359fe730f3fe/dist/version.json)

### Changed and removed

- One Start/Pause button replaced the earlier live controls. Fields and labels remain readable and editable while running. Pause and restart to apply pending settings.
- Removed the activation dialogue and dimmed controls. Windows SmartScreen warnings may still appear.

## 1.0.0 · 21 December 2026

[Source](https://github.com/Suppini/DuoDraft/tree/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c) · [Changes](https://github.com/Suppini/DuoDraft/commit/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c) · [58 local checks](https://github.com/Suppini/DuoDraft/blob/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c/Tests.txt) · [Version and SHA-256](https://github.com/Suppini/DuoDraft/blob/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c/dist/version.json)

### Initial release

- A standalone Windows EXE for .NET Framework 4.8 with local configuration, preview and live modes, activity log and tray controls for pause and exit.
- Optional role-independent Auto-Accept, initially off.
- Hover, lock-in and automatic bans with two backup choices each. Separate secondary picks with shared bans and spells. Practice mode skips the role filter.
- Adjustable delays, League folder, two summoner spells and one optional team message per champion select.
- Automatic two-person lobby detection without entering a name. Request first pick for role or order. Auto-accept only for an identified duo, otherwise leave requests manual.
- Startup and manual update checks, confirmation before installation, SHA-256 verification, backup and restart.

This was the first DuoLink release. The older Duo Draft project has a separate history.

