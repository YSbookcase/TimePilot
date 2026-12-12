# Automatic backup schedule

In Preferences > Data > Automatic backup, choose "Automatic throughout day" or
set one local time each day with "Only after a set time." The retention count controls how many automatic ZIPs
are kept, not when a backup runs. The next check reflects saved settings and is
not a promise that a ZIP will be created. Hover over or press the help button
to read the policy, and select the latest result to view the path or error.

- Automatic mode keeps the existing checks. In scheduled mode the app checks
  at or after the specified time on the same local day, including after a later
  launch or resume. It does not wake the PC or make up previous days.
- There is at most one successful automatic backup per local day. The existing
  database modification-time gate still applies; a settings-only edit may not
  produce a new ZIP. This change does not extend that gate to WAL-only changes.
- An active data operation postpones a scheduled check. If a scheduled attempt
  fails, same-day retries wait an hour, including after reopening the app.
  Retention and ZIP verification use the existing backup service.
- If a daylight-saving transition skips the configured time, the check uses
  the first valid local minute. When the time occurs twice, the first
  occurrence is eligible. The once-per-day limit still applies.
- Both modes are Community features. Multiple times and schedules by weekday
  are outside this change.

## Desktop smoke test

Use an isolated test profile and an external test folder. Enable automatic
backup, pick a local time a few minutes ahead, and save. Confirm the saved
time and next check are separate. Verify there is no early ZIP and a ZIP appears
when the app is active at the time and its DB has changes. Repeat on a fresh
test day with the app closed or asleep before the time and reopened or resumed
after it. Reopen again and confirm it does not create a second daily ZIP.
