# Current-First Foreground Import

This is the foreground analysis policy for a separate future import mode. It is
not the backup-priority keep-later restore in #346. The core analyzer receives
foreground intervals and resolved app keys and never accesses SQLite itself.

- Current data always wins. Compare the complete candidate with all current
  foreground intervals. Touching endpoints (`end == start`) are not overlap.
- Default: only fully disjoint backup rows are added. Optional same-app edge
  mode: after confirming that every overlapping current row belongs to the same
  app, return only the candidate pieces outside the earliest and latest overlap.
  Never fill gaps between those overlaps and never join two rows into one session.
- Any different or unresolved overlapping current app rules out the whole backup
  row, including its otherwise free edges. An unresolved backup identity is also
  not imported. Mutually overlapping backup rows are reported rather than picking
  a winner. Reversed intervals are ineligible.
- Returned segments describe time bounds only, not credited active duration.
  The DB preview excludes clipped edges when the stored duration does not cover
  the full original interval or the last observation contradicts its end.

## Read-Only Preview

File > Restore backup > choose ZIP > Preview backup record import. The app keeps
recording and captures the current DB through the SQLite backup API. It opens
only the captured DBs for analysis. The checkbox switches between precomputed
plans; the table shows the original and candidate intervals, reason and counts,
with All / Candidates / Excluded filters. Ordinary sessions cannot apply it.
For foreground rows, the result names the specific app-matching problem
when available (missing app, ambiguous name, or missing or different path).
A valid zero-length observation can be saved as a point without adding usage
time. An existing foreground or idle record at that time takes priority.
An open foreground record with valid last-observed evidence is bounded to
that observation and stored with its end marked unconfirmed. Startup uses
the same bound for abandoned rows; the ZIP is not changed. The existing
timeline and switch-count calculations are unchanged. With same-app edges off, the reason
tooltip shows eligible edges; with it on, the output column shows the exact
intervals to add.

Start with **Preview selected dates** in the developer restore chooser to
avoid building a full preview first. The preview's **Import dates** control
also lets you change or clear the range without closing the preview. The
progress indicator stays visible while import is disabled. If reanalysis
fails, the previous results and date selection remain available.
Selecting dates reanalyzes the ZIP for the selected local calendar days,
including both selected dates. Intervals that cross the selection boundary
are shown as excluded and are not trimmed. Recorder events must also be
within the selected dates. The same bounds are used during apply and for the
test database output. The source ZIP and other restore modes are unchanged.
Large imports can be reviewed one period at a time, with separate approval
for each apply. A range boundary can exclude an interval, so use a range that
contains the entire interval if it must be imported. Do not split a
backup-priority restore into separate replacements.

A synthetic run with 600,000 backup process rows and 350,000 current rows
took 1.44 seconds for one selected day, 3.06 seconds for all dates, and 10.05
seconds for transactional recheck and 250,000 inserts. This excludes backup
creation, the optional safety ZIP, and UI rendering. Date-limited previews
still open the full ZIP and scan timestamps; they avoid materializing and
analyzing unrelated process rows.

### Idle records and cross-type conflicts

In the opt-in developer profile, the record type selector also shows **Idle time** for the same
captured inputs. It lists closed, non-overlapping candidates separately from
records excluded by current foreground or idle activity, backup foreground or
idle overlaps, missing end times, invalid intervals, or unresolved app links.
An open current idle record occupies time through the analysis timestamp.
Endpoints can touch without overlapping. The same-app edge option applies only
to foreground records; idle records are never clipped or joined.

The foreground plan excludes any backup interval that overlaps current idle
time, even when the same-app edge option is on. An idle candidate that overlaps
backup foreground activity is excluded, rather than applying two opposing
activity states. Idle candidates with no app reference keep it empty. A linked
idle candidate uses the same conservative app matching as foreground records.

The record type selector changes the view, not which candidates will be applied.
Confirmation and completion show each count. If analysis fails, other results
remain visible but in-place import and test output are unavailable.
The separate **Create test database** output still adds only foreground records
and is offered in the foreground view.

### Process runtime

Process import preserves concurrent execution: records for different resolved
apps or different PIDs do not conflict, either with current rows or with other
backup rows. Import only within gaps in current ActiveLogbook runtime history.
When a valid process span crosses recorder coverage, keep only the
non-overlapping parts bounded by its observations. Keep tracking flags and
do not split records whose stored duration cannot be reconciled with their
timestamps. The preview lists the parts that will be added.

- A resolved app, PID, and exact recorded start together identify a duplicate
  against the current DB. Keep the current row unchanged. PID alone is not an
  identity: it can be reused or belong to a different computer.
- For the same resolved app and PID, overlapping spans with different starts
  require review. An open current row is compared only through its last
  recorded observation. Conflicting rows within the backup are not added.
  The data does not reliably identify a source computer and boot for each row,
  so this policy cannot establish cross-PC process identity in every case.
- A closed row whose start, end, and observations agree at one instant is a
  valid zero-duration observation. Import it without adding elapsed time if
  its instant is not covered. A closed recorder session covers its start
  but not its end; an open session covers through the analysis time.
  Open backup rows with trustworthy first and last observations are bounded
  by those observations and kept only within recorder gaps. The resulting
  closed-in-storage rows carry `end_unconfirmed`; neither backup creation
  time nor the sampling interval extends the record. Old backups without
  that column remain readable. Invalid or unbounded records, unresolved app
  links, and rows crossing a selected period boundary are excluded separately.
  The process preview shows exclusion totals and local path comparisons.

Recorder gaps come from current recorder execution history, not from process
spans or an empty process list. Applying process rows alone does not modify
that history.

### ActiveLogbook runtime and Windows events

A closed recorder session is added if it does not overlap a current recorder
session or another eligible backup session. Open current sessions are
protected through analysis. Events do not make an otherwise eligible session
ineligible.

An event with a valid timestamp inside the selected dates and its backup
session can be added independently. Existing events take priority at duplicate
or contradictory timestamps. Orphaned events are not added. Accepted events
point to the newly inserted recorder session, including lifecycle events and
unpaired observations. Only ordered lock/unlock and suspend/resume pairs
within that session, without conflicting current state, contribute duration.
Unpaired events and lifecycle markers do not change existing Windows state.

Source Windows boot estimates are not transferred. For example, a backup
recorder session from 09:00 to 10:00 cannot extend this PC's Windows timeline
back to the backup's 06:00 boot estimate. Only the verified execution interval
and its linked events can change historical coverage.

Reopening the preview from the same restore chooser reuses the previous analysis,
its captured files, and the checkbox/filter selection. The analysis timestamp
identifies that frozen result. **Analyze again** requests a fresh snapshot;
a failed refresh leaves the previous result available. Closing the restore
chooser releases its temporary evidence. An exported test folder is independent.

### Developer Verification Output

In an unpackaged `--data-dir` session, **Create test database** is available if
at least one interval can be added. Confirm the count, choose an external parent
directory, and the app creates a new test directory containing `timepilot.db`
and `settings.json`. Automatic backup is disabled in the cloned settings to
avoid writing to the original backup folder when opening the result. The
working database and its settings are not changed. Ordinary launches expose
only the preview. The result excludes activity recorded after the preview.

To inspect it in Visual Studio, launch a separate development profile targeting
the displayed test directory and verify its actual DB path before F5 testing.
User-selected test output remains on disk and contains private data; it is not
a replacement for the working DB or a complete backup.

Same-name apps match only when both paths are present and agree. A same-name
path difference or missing path stays unresolved; backup-only names are distinct
candidates. A backup row must have a valid closed interval. For an unfinished
current row, a valid last observation bounds the known span in this preview;
without one, the span through the snapshot observation time is treated as unknown
occupation instead of something the backup can overwrite. This is not approval
to apply to a live DB.

Runtime, idle, and point events use separate overlap and reference rules.
Manual identity choices remain separate. This import is in scope for Community,
but actual apply is developer-only pending verification. See the
[restore policy](RESTORE_MERGE_POLICY.ko.md).

## Offline Result DB

`CurrentFirstForegroundStaging.Build` binds a reviewed preview to the hashes of
both closed input snapshots. It rejects changed inputs, revalidates the schemas
and reruns the selected analysis against those same bytes. It copies the current
snapshot to an owned staging file, appends only selected foreground rows in one
transaction, verifies the result, and moves it into a new output path. It never
overwrites an existing DB, touches settings, or replaces an active database.

Current app IDs, assignments, and metadata are preserved. A backup-only app is
added only if it has an accepted row. Its category is matched by canonical
builtin name or custom name; a missing nonconflicting custom category is created
once with import provenance. Existing colors and ordering are not overwritten.
Ambiguous categories are left unassigned, and backup aliases are not copied.
Whole accepted rows keep recorded
duration. Supported edges get their own row and duration. The result reports
backup-to-result row IDs for verification without changing the DB schema.

## In-place Developer Test

Use a disposable copy of the current DB in the separate Visual Studio
`RestoreSandbox` profile. Add `TIMEPILOT_ENABLE_FOREGROUND_IMPORT_TEST=1` as
an environment variable only in that profile. Do not enable it for
`SharedStoreData`. Windows Store launches do not expose this action.

1. Open an older ZIP with known missing records, choose **Import backup records
   into current data**, and then **Open import preview**. This does not change
   the database. Ordinary launches expose only the separate, read-only preview
   button. Leave the preview open,
   switch apps for a while, then return. The local
   `artifacts/RestoreSandbox/sample-combined-import.zip` smoke-test fixture has
   2 foreground intervals, 1 idle interval, 1 process interval, 1 recorder
   interval, and 4 linked Windows events from December 2, 2026, 09:00 local time
   in Korea. It contains no real usage data. Use it only in `RestoreSandbox`.
2. Choose **Import into current DB**. Verify the path shown is the disposable
   copy. **Create a safety backup before importing** is on by default. If the
   planned intervals or app targets have changed, the app writes nothing,
   creates no safety ZIP, and requests approval against a fresh preview.
3. Verify the newly imported intervals and the activity recorded with the preview open
   both appear. Reopen the same ZIP and verify no interval is eligible a second
   time. Restart the sandbox and check that both sets of records persist.
4. For a ZIP with open process rows, choose **Process runtime** and open
   **Exclusion reasons**. Hover over an unresolved app result to compare paths.
   For a candidate with an unconfirmed end, verify that the displayed import
   interval stops at the last observation (or earlier at a recorder boundary).
   After applying on the disposable copy, check that the process detail
   labels the segment **End unconfirmed**, not **Running**.

Recording continues during ordinary analysis and review. Only during actual
apply, sampling pauses while the app drains background work and compares the
latest DB and app links inside the write transaction. It does not end the
current session or replace the DB file. Only approved foreground, idle, process,
recorder, and Windows event records and any required new app references are
appended in a single transaction. The newest open foreground
session is protected through the comparison time, even when its stored last
observation is earlier; open idle records also occupy time through that comparison.
Settings, other activity tables, and existing rows
are not imported or changed. If validation or any insert fails, the import
transaction does not leave partial results.

When selected, the app creates a standard backup ZIP under the sandbox data
folder's `backups/before-import` after revalidating the plan and before any
inserts. It includes the current DB and any saved settings, but not logs.
If ZIP creation or validation fails, no records are added. If the ZIP succeeds
but a later write fails, the ZIP remains and the app shows its path. The ZIP
is a restore point, not an undo command: replacing the DB with it later would
also replace records added after the ZIP was made.
If the combined fixture was already imported, use the local
`artifacts/RestoreSandbox/sample-import-safety.zip` instead. It uses the same
synthetic activity pattern on December 1, 2026, and can be applied without
resetting the sandbox DB.

The automated integration fixture generates a regular backup ZIP using the
application's backup service. It covers a matching path, a different-PC path
and a missing path on either side. It also verifies activity written during
preview, original-row preservation, historical coverage without imported boot
extrapolation, and a second apply that changes nothing. Safety ZIPs are checked
by using whole restore into a separate directory, with both rollback journal
and WAL databases. On a fresh install, missing settings use defaults for
preview without writing settings into the current directory.

A backup that lacks columns needed to verify any requested record type is
not merged. Such a ZIP can still be eligible for the separate whole restore
mode; do not use whole restore as a substitute for append-only import.

Real databases from different PCs and larger backups still warrant separate
verification on disposable copies before release. The timing below does not
include the optional pre-apply ZIP.

For the real cross-PC check, make a standard ZIP on the other PC and use an
independent copy of the receiving PC's data. Verify that conflicting app
paths are shown as unresolved, that the receiving PC's aliases, settings and
records remain, and that a second apply adds nothing. Restore the safety ZIP
into another disposable directory and verify it contains the pre-import state.
Do not use `SharedStoreData` for these checks. Keep the actual apply action
behind the developer gate until the release checks are complete.

One local synthetic run with 100,000 backup and 500,000 current process rows
took 2.37 seconds for snapshot and preview, and 1.56 seconds for transactional
recheck and apply. The overlapping load rows were retained only in the current
DB. This measures the storage path, not UI rendering or the wait for background
sampling to finish, and is not a release performance guarantee.
