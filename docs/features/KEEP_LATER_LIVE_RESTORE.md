# Keep-Later Live Restore (#346)

This supersedes the earlier preparation-only limitation **for the keep-later
method**. Import backup records into current data is still disabled and separate.
The older preview/offline workspace internals are no longer reached from the
ordinary restore chooser. Neither restore method is preselected.

## User Flow

File > Restore backup > select ZIP > Return to backup state and keep later records
> Analyze restore. Confirm pausing and review the analysis before deciding whether
to save an external safety ZIP (checked by default). Choose a private external
folder only when exporting the ZIP, then explicitly confirm the restore.
The application closes current sessions, drains process sampling and keeps
recording paused through final review/application. Cancelling resumes the original
data. Final approval is explicit and defaults to Cancel, not Apply.
Conflicting background view reads are drained before storage closes, new refreshes
are gated during review, and cached/pre-restore query generations are invalidated
before displaying the reopened database.
After pause confirmation, a foreground progress dialog shows the current stage
while capture, analysis, result validation, or safety ZIP creation runs. The bar
is indeterminate. The dialog hides before review and reappears for recalculation
or application. A blocked plan never reports safety ZIP creation.

The review shows cutoff, first record dates, retained/replaced record counts and
blockers. A warning identifies when the backup starts later than current history;
the cutoff rule is a replacement, not gap-fill, even for gaps within the backup.
The summary is separate from three read-only views: adjusted intervals (original,
last observation, retained), app mapping (both paths and filtering by mapping
status), and unresolved end times (filter by backup or current). The interval view
lists adjustments, not every session or every overlap between databases. Detailed
diagnostic codes stay in Diagnostics. In App mapping, select a path-conflict row
and choose a backup app. The same-name candidate and other unclaimed backup apps
are available; the picker shows the target path and category. No choice is made
by default. A choice recalculates from the same frozen inputs, and requires fresh
approval. It does not alone change live data. Reserved or duplicate targets and
conflicting user-assigned categories remain protected. Separating same-name app
identities remains follow-up. Applying requires acknowledging the policy and then
approving the separate final confirmation (Cancel is the default).
Current settings are always kept in this first supported mode. Backup-settings
restore is not silently performed.

## Boundary Policy: keep-later-observed-clipping-v2

- Require valid backup metadata time, not an inferred heartbeat cutoff.
- Retain backup records before cutoff and current records at/after cutoff.
  Point events exactly at cutoff belong to current. Backup rows starting at/after
  cutoff are omitted and counted explicitly.
- Clip crossing intervals to their selected side on **copies**. Updated duration
  is the smaller of the stored duration (when present) and clipped interval length;
  do not inflate accumulated time. First/last observations are clipped to bounds.
- Open backup or historical current foreground/process/runtime sessions can end
  only at a confirmed last observation, clipped to the retained side. Mark runtime shutdown reason
  `restore-boundary`, not a normal application exit. No unobserved tail is added.
- The live workflow closes active current sessions before capture. Unclosed
  historical rows without a confirmed observation still block if not already
  excluded by the backup cutoff. Idle sessions have no observation column.
  The review reports the unresolved counts for backup and current data separately.
  A blocked plan produces no result database or safety ZIP.
- Invalid/offset-free timestamps, unknown schemas, missing runtime parents and
  ambiguous identity/user assignments still block. Do not force-enable a blocked
  plan. Backup metadata wins for matched app/category identities as shown in
  review; new current identities are retained. The existing user-assignment
  conflict blocker is not bypassed.
- A path difference blocks only when the current app is referenced by a retained
  foreground/process/idle record. Otherwise backup metadata remains authoritative
  for the matched app. Explicit user classification conflicts are still checked,
  even when no current activity for the app is retained. The offline preview
  retains its conservative analysis policy.

An upgraded `apps` table may lack one or both category foreign-key declarations
because historical upgrades added those columns without `REFERENCES`. Both
category references are still validated against actual category rows in the input
and generated result. Other unexpected foreign-key declarations remain blocked.

Raw current snapshots and original settings are retained independently of the
normalized copies. `policy.json` records the boundary policy, counts, plan hash
and diagnostics. Recalculations use one owned temporary folder and reuse the
normalized snapshots. The optional safety ZIP covers the unnormalized current
snapshot/settings, is created after confirmation, and is never deleted by working
file cleanup. Normal cleanup deletes only known temporary files in the current
operation's directory; crash/uncertain recovery can leave evidence. Older
operation folders are not cleaned automatically.

## Swap, Reopen And Failure Recovery

After all recording writers are closed, Seal switches SQLite to DELETE journal
mode and refuses leftover sidecars or an active conflicting writer. Capture uses
the SQLite backup API; do not copy live main/WAL files. Immediately before apply,
recheck the sealed live-file hash, current settings, result integrity/schema and
safety ZIP hash/contents when requested. Live recording remains paused from capture
through approval; changed evidence means capture/review again, not an
automatic overwrite.

Copy result to a new sibling, flush a version-1 Installing receipt to
`timepilot.db.keep-later.json`, then use Windows File.Replace with a unique sibling
rollback DB. Verify original rollback bytes and new DB before reopening storage.
Commit the receipt only after app initialization succeeds. Keep rollback evidence
and safety ZIP; settings files are not replaced.

If validation/reopen/commit fails after swap, close partial storage, clear SQLite
pools, restore a verified copy of the rollback DB, preserve the failed DB, and
reopen the original. A failure of that recovery is explicitly RecoveryRequired;
do not start recording against uncertain storage. No legacy EXE fallback is used.

Startup checks pending receipts before normal app storage initialization. If the
packaged target has pending evidence, it is checked before migration/path fallback.
If the
file exactly matches original, clear the pending operation; if it exactly matches
the staged result and rollback evidence is valid, restore original. Unexpected
contents, unknown states/schemas, missing evidence or sidecars stop startup for
manual recovery rather than guessing. A crash during app reopen may leave new
initialization writes, causing this conservative manual-recovery path. This is
not a guarantee of fully automatic recovery from all power/disk failures.

Atomic rename and flushed receipt reduce torn state; they do not guarantee media
durability under power loss. Receipts/hashes are local accidental-change evidence,
not authenticated authorization. Files contain private, unencrypted activity data.
Retain them for recovery, do not attach them to public issues. Cleanup/retention
and recovery UX remain follow-up work.

## Verification

Synthetic tests cover real target replacement, retained records/FKs/settings,
optional safety backup with mandatory internal rollback, shared analysis workspace
and cleanup, stale inputs/results/settings/safety, locked target,
reopen failure before/after partial writes, recovery failure, interrupted rename,
unexpected changed DB, receipt traversal rejection, boundary clipping, observed
open sessions, omitted backup events and unobserved idle blocking. KO/EN forms
verify mode selection, consent, blocked plans and Cancel default.

```powershell
dotnet test TimePilot.Tests/TimePilot.Tests.csproj -c Release --no-restore
dotnet test TimePilot.Analytics.ConsumerTests/TimePilot.Analytics.ConsumerTests.csproj -c Release --no-restore
```

## Manual F5 Check

**Actual Apply is destructive. Do not use everyday SharedStoreData for the first
application test.** SharedStoreData remains correct for ordinary development/UI
inspection; its DB is real user data. No agent-run tests launch it.

1. Create a normal full backup ZIP. Extract its timepilot.db/settings.json into a
   disposable external folder while no app is using that folder.
2. In Visual Studio create a separate RestoreSandbox launch profile, using the
   same executable project and `--data-dir "<absolute disposable folder>"`.
   Do not overwrite the existing SharedStoreData profile. Exit other app instances
   and F5. Check [DEV] and the actual DB path before any restore.
3. Select a known earlier ZIP, choose keep-later, and analyze. Cancel from review
   first. Confirm recording resumes without database replacement or a folder prompt.
4. Repeat and approve only a blocker-free plan. Check folder selection appears
   only with external ZIP checked; verify the requested ZIP exists after apply.
   Confirm earlier data comes from backup, later data and settings remain, and
   new records continue. Exit/reopen the same sandbox profile and check persistence.
5. A blocked unknown/open session is a supported refusal, not permission to edit
   the SQLite file manually. Report diagnostics with personal data removed.

The first actual-PC sandbox lifecycle check remains user-run. No version bump,
Store deployment or Pro public contract change is part of this PR. #346 is not
closed merely by implementing this method: manual verification and remaining
policy/UX cases must be reviewed before release.
