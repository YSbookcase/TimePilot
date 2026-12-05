# Keep-Later Snapshot Review UI (#346, Phase 5)

Historical preparation scope: the ordinary restore chooser now uses the
[integrated keep-later restore flow](KEEP_LATER_LIVE_RESTORE.md). The separate
capture/preview entry points described below are not offered in that chooser.

## Scope

The restore chooser now exposes **Capture snapshot for verification**. It is
separate from the existing Full restore action. This flow closes current tracking
sessions, obtains frozen evidence, resumes recording, and opens a snapshot review
window. It can create an offline safety workspace; it cannot replace live data.

The normal `SharedStoreData` development profile remains supported. It records
to the real Store data folder, not an isolated test database. Capturing a snapshot
therefore ends/restarts real tracking sessions and introduces a brief recording
gap. No actual user's data was used in automated tests or agent-run app sessions.

## Lifecycle And Evidence

- Ask explicitly before pausing. Disable competing data operations and prevent
  user-close/exit while preparation is open. Reject entry during automatic backup.
- Stop the sample timer, await the in-flight process sampler (15-second timeout),
  end idle/foreground/process/runtime sessions with `restore-preparation`, dispose
  storage, and capture the DB through the existing SQLite backup API. Settings
  are copied under a read lease. The selected ZIP is held open while extracting
  its DB/metadata; duplicate reserved entries are rejected.
- Resume original storage in a finally block, including on capture failure. A
  resume failure disposes partial storage and explicitly tells the user to close
  and reopen the app rather than claiming recording has resumed. No EXE-folder
  fallback is selected. Automatic backup remains gated during review.
- Analyze only the retained temporary copies, after recording resumes. A new
  preparation is created; earlier overlap analysis is not authorization and is
  cleared after returning. Later live writes/settings edits are not included in
  this snapshot and do not mutate it. A future live-apply flow must obtain fresh
  evidence and approval; this review never authorizes a subsequent live swap.
- The review requires explicit settings selection. Unresolved blockers disable
  result creation. Existing crossing/open/reference/user-assignment blockers are
  not bypassed. Ordinary historical snapshots may legitimately remain blocked.
- Result creation requires a separate confirmation and private destination-folder
  selection. Work is off the UI thread. Progress describes stages, not a time
  percentage. Close while building requests cancellation and waits for the stage;
  duplicate submissions are ignored. Completion disables repeat generation;
  failure/cancellation displays the retained workspace path when available.
- Closing review deletes only the capture's exact owned temporary files. Safety
  workspaces selected by the user are retained, with the phase-4 privacy/disk-space
  limitations. Do not upload these files to GitHub. Crash cleanup of capture
  directories is not implemented.

The full-replace action remains unchanged. Enter defaults to Cancel in the chooser
when snapshot preparation is available so closing review does not accidentally
approve full restore. Import/keep-later live-apply radio buttons remain disabled.

## Manual Verification In Visual Studio

Use the existing `SharedStoreData` profile for ordinary development. A disposable
data-folder copy is preferred for restore-related experiments. Do not alter the
launch profile silently; check the `[DEV]` title and installation/data information.

1. Fully exit any Store/older build app, then F5 using `SharedStoreData`.
2. Open File > Restore backup and select a known backup ZIP. **Do not choose
   Continue full restore** for this check.
3. Click Capture snapshot for verification, review the pause warning and confirm.
4. When the review opens, select Keep current settings. Review blocker reasons.
   A crossing session or missing reference may block output; that is expected,
   not an instruction to force-enable it. Close and confirm recording continues.
5. For a compatible closed synthetic/disposable dataset with no blockers, create
   a verification result in a private folder. Check the completion/path, safety.zip,
   result.db and operation.json. This does not restore the running database.
6. Close both review and chooser using Cancel. Confirm new records appear and
   the active DB path is unchanged. Then exit/reopen the same development profile
   and confirm records remain. No Store package rebuild is needed for these checks.

## Automated Verification

Tests cover capture byte preservation, independence from resumed source changes
and ZIP removal, reserved-entry rejection, KO/EN forms, settings/confirmation gates,
duplicate actions, close/cancel behavior and chooser locking. Synthetic screenshots
can be saved through the existing TIMEPILOT_TEST_SCREENSHOTS environment variable.
Real WinForms tracking pause/resume on the development PC remains a manual check;
the automated tests do not launch the app against a user's Store database.

```powershell
dotnet test TimePilot.Tests/TimePilot.Tests.csproj -c Release --no-restore
dotnet test TimePilot.Analytics.ConsumerTests/TimePilot.Analytics.ConsumerTests.csproj -c Release --no-restore
```

Remaining: explicit crossing/open-session and reference timing policy, tested live
replacement/reopen with verified rollback and crash recovery. #346 remains open.
No version bump, Store deployment, Pro contract or WAL-consumer change is included.
