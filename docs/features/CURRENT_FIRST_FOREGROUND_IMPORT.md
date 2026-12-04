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
  a winner. Nonpositive candidate intervals are reported as ineligible.
- Returned segments describe time bounds only, not credited active duration.
  The DB preview excludes clipped edges when the stored duration does not cover
  the full original interval or the last observation contradicts its end.

## Read-Only Preview

File > Restore backup > choose ZIP > Preview backup record import. The app keeps
recording and captures the current DB through the SQLite backup API. It opens
only the captured DBs for analysis. The checkbox switches between precomputed
plans; the table shows the original and candidate intervals, reason and counts,
with All / Can be added / Excluded filters. The window has no Apply button.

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

Runtime, idle, and point events need separate overlap and reference rules.
Manual identity choices and Community/Pro availability for actual import remain
separate. See [restore policy](RESTORE_MERGE_POLICY.ko.md).

## Offline Result DB

`CurrentFirstForegroundStaging.Build` binds a reviewed preview to the hashes of
both closed input snapshots. It rejects changed inputs, revalidates the schemas
and reruns the selected analysis against those same bytes. It copies the current
snapshot to an owned staging file, appends only selected foreground rows in one
transaction, verifies the result, and moves it into a new output path. It never
overwrites an existing DB, touches settings, or replaces an active database.

Current app IDs and metadata are preserved. A backup-only app is added only if
it has an accepted row; only its process name, display name and path are copied,
not backup category assignments or aliases. Whole accepted rows keep recorded
duration. Supported edges get their own row and duration. The result reports
backup-to-result row IDs for verification without changing the DB schema; durable
provenance and an apply action are not yet exposed in the app.
