# Taiga open-issue report

TG-378 / TG-379: rerunnable open-issue counts by severity for quality-plan metric T8.
Run from the repository root with Python 3 (standard library only):

```sh
python3 tools/taiga-issue-report/report.py
```

If a macOS Python installation reports `CERTIFICATE_VERIFY_FAILED`, point it at
the system CA bundle (TLS verification remains enabled):

```sh
SSL_CERT_FILE=/etc/ssl/cert.pem python3 tools/taiga-issue-report/report.py
```

The default public project is `1773036`; use `--project ID` to select another
public Taiga project. No login or token is needed. Requests are read-only.
The report prints the project, UTC retrieval time, number of issues scanned,
each configured severity (including zero counts), and the total open count.
An issue is open when Taiga's `is_closed` flag is false, regardless of its status
name. All issue types are included, as specified in the story.

The script follows the API's `x-pagination-next` header for both issues and
severity labels and checks totals against `x-pagination-count` when supplied.
Network/HTTP failures, invalid JSON, unknown open-issue severities, duplicate
records, and incomplete results produce an error on stderr and exit code 1,
without printing a partial report. Each request has a 30-second timeout.
Pagination is not an atomic snapshot: rerun if issues change during collection.
See the [Taiga API documentation](https://docs.taiga.io/api.html).

Optional capture for the final-build evidence:

```sh
python3 tools/taiga-issue-report/report.py > /tmp/taiga-open-issues.txt
```

Check the exit code before using captured output. Counts reflect the current
project, not historical issues at a build date. Rerun at the final-build cut and
record the build stamp alongside the report in the results sheet. The T10 log
reports and results-sheet entries remain separate work under TG-379.

Run the offline regression checks:

```sh
python3 -m unittest discover -s tools/taiga-issue-report -v
```
