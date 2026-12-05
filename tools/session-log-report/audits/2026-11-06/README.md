# TG-378 / TG-379: November 6 event log results

Audit performed November 27, 2026 (America/Phoenix), using the existing reporter
at repository commit `85cda39`. This records the event-log portion of T10;
final-build measurements and results-sheet entry remain pending.

## Source and reproduction

The supplied Desktop folder, displayed in Finder as `11/6 Session Logs`, is
`11:6 Session Logs` on disk. Its original download name was
`drive-download-20261128T013229Z-1-001`. It contains 33 JSONL files and no index
spreadsheet. [sources.sha256](sources.sha256) records all 33 input file hashes.
Raw logs remain outside the repository and were unchanged by this audit.

From the extracted log folder, run (replace `/path/to/repo`):

```sh
PYTHONDONTWRITEBYTECODE=1 python3 /path/to/repo/tools/session-log-report/report.py . --since 2026-11-06 --output /tmp/nov6-sessions.csv
```

The date filter means November 6 at 00:00 UTC. It selects 31 unique sessions
starting between November 6 at 23:39:16 UTC and November 7 at 03:51:33 UTC:
November 6, 4:39–8:51 p.m. in America/Phoenix. Two October 29 sessions are excluded.
All selected sessions are Android, Event mode, with device name `Quest 3` and
the exact build stamp:

```text
ddbdffc1a65f 2026-11-05T22:13:43.7455410Z event v66
```

No build filter was needed because all selected logs share that stamp.
[report.txt](report.txt) contains reporter stdout with only its output destination
normalized to `sessions.csv`. [sessions.csv](sessions.csv) contains 31 rows with
source filenames relative to the input folder. The report exited successfully
with empty stderr: no rejected files, duplicate IDs, or invalid metric warnings.

## Results

| Metric | Event result | Target | Outcome |
| --- | --- | --- | --- |
| T10 event completion | 64.52% (20/31) | >= 70% | Below target |
| T10 abnormal exits | 0.00% (0/30 eligible) | 0% | Meets target for eligible logs |
| Worst scene load | 4.80 s | <= 10 s | Meets target |
| Frame overruns > 17.4 ms | 1.10% | < 1% | Above target |
| Weighted frame rate | 71.49 FPS | No separate FPS target in reporter | Informational |

Independent parsing of the raw JSONL, without importing reporter modules,
confirmed 2,396 selected records, 20 completions before the first clock expiry,
30 ended sessions, and one latest unended session. Each session's completion,
exit state, and record count agrees with the saved CSV. All 16 existing reporter
regression tests passed.

Independent decimal arithmetic also confirmed 31 load samples (maximum 4.799 s)
and 129 performance samples, weighted over 6,509.7 seconds: 71.4930826305 FPS and
1.1047728774% overruns. SHA-256 comparison before and after reporting confirmed
that all 33 source files were unchanged.

## Interpretation and remaining work

- The latest session, `b6fb9d7894da4026a075273ecf0c390c`, starts at
  `2026-11-07T03:51:33.5212070Z` and ends with `application_paused`, without a
  `session_end`. The reporter labels it `open` and excludes it from the exit-rate
  denominator. It remains in the completion denominator and has no completion.
  This describes the supplied snapshot, not whether a headset is still running.
- No logs later than that session were supplied. Open-session detection uses
  device names and assumes each name identifies one headset; the shared label
  `Quest 3` alone cannot establish how many physical headsets contributed logs.
  Recheck the exit result if additional headset logs become available.
- Completion counts Event sessions as visitors under the existing metric rule.
  The logs do not establish unique people or distinguish staff/test sessions.
- These results apply to the supplied event snapshot. They are not final-build
  measurements and do not establish a historical T8 Taiga issue count.
- After the November 29 cut, rerun the Taiga issue counter for T8, run the session
  reporter with the exact final build stamp for T10, and enter the event and
  final-build results with their dates/build stamps in the results sheet.
