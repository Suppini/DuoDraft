# Release checks

## Automated

The Windows workflow builds and runs the test suite against .NET Framework 4.8, then compiles the release. On a disposable runner it opens the published 1.14.1 desktop app using a sample German support profile. A harness stages the candidate as the real replacement helper, waits for its acknowledgement, and closes the old window. It checks the child window, executable, backup and settings. A separate failure-only test binary deliberately damages the test profile and exits with code 23 to exercise rollback. This binary is excluded from distribution.

The harness starts at the replacement handoff. It does not click the download button. Manifest selection, hash rejection, channel changes and scheduling have separate tests. League responses in automated checks are simulated.

The recovery tests follow the worker across multiple polls. They inject an empty session, a failed read around a dodge, unavailable lobby data, a failed requeue write, a timeout on the first of two ready checks, and an unconfirmed pick. They check the number of outgoing attempts and the worker state. A separate case supplies practice data after the first poll and checks that no requeue occurs.

## Manual Windows and League checklist

Record Windows version, display scaling, League patch, profile and app build. Keep screenshots and exported diagnostics private until you have checked for personal data. Mark each case passed, failed or untested.

| Scenario | Expected result |
| --- | --- |
| Diagnostics | Check the offline count, connect, disconnect and recover. Switch all seven languages. Export and inspect a report with a private test chat message. Verify no real names, paths or message contents. |
| New install with no existing data | English language picker, warning, paused, Stable channel, Auto-Accept only. All champion slots empty. |
| Upgrade on a test PC | Back up the settings folder. Use Check now and Update now outside a draft. App returns paused at the expected version. Verify custom profile, timing and colours. |
| Client closed, opened and restarted | Quiet waiting, connection and correct status. Verify that a stale party is never used. |
| Tray and displays | Minimise and restore, launch a second time, try 100%, 125%, 150% and moving between displays. Check menu clipping and click targets. |
| League patch day | In a permitted test environment, check champion and spell icons, role names and status changes. Treat unknown actions as manual. |
| Solo custom game | With an all-role profile and a confirmed Classic mode, verify one configured pick and at most one draft message. With a Support filter and no role, verify no pick. No automatic requeue. |
| Practice Tool | Verify a delayed practice signal is recognised, the role filter is bypassed only in practice and no chat or requeue occurs. |
| Support profile and autofill | Check that off-role picks, bans, spells and outgoing swaps remain inactive. |
| Party and timing | Verify party membership, independent incoming and outgoing choices, pending swaps and a simultaneous pick round. |
| Interrupted draft | Check that an already running search is not duplicated and that manual cancellation wins. |
| After game | Verify previous party display and that optional messages are confined to the intended lobby. |

Do not publish a candidate when installation, settings preservation or a safety check fails. Document any untested manual cases separately.
