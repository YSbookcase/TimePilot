# Current-First Foreground Import

This is the foreground analysis policy for a separate future import mode. It is
not the backup-priority keep-later restore in #346. The analyzer receives closed
foreground intervals and app keys resolved by the caller. It does not read or
modify either database, infer app identity, or enable a restore menu action.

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
  A future writer must preserve provenance, validate timestamp/duration payloads,
  and bind analysis to fresh input evidence before writing.

Runtime, idle, and point events need separate overlap and reference rules. The
import preview, database write, and Community/Pro availability are not enabled
by this offline analyzer. See [restore policy](RESTORE_MERGE_POLICY.ko.md).
