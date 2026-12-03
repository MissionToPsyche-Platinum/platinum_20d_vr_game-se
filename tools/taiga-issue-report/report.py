"""TG-378 / TG-379: count open Taiga issues by severity for quality metric T8."""

import argparse
from datetime import datetime, timezone
import json
import sys
from urllib.error import URLError
from urllib.parse import urljoin, urlsplit
from urllib.request import Request, urlopen

API = 'https://api.taiga.io/api/v1/'
PROJECT = 1773036


def fetch_all(endpoint, project):
    """Follow Taiga pagination and reject incomplete or repeated results."""
    url = f'{API}{endpoint}?project={project}'
    records, seen_urls, seen_ids = [], set(), set()
    expected = None
    while url:
        if url in seen_urls:
            raise ValueError(f'{endpoint}: repeated pagination URL')
        seen_urls.add(url)
        request = Request(url, headers={'Accept': 'application/json'})
        with urlopen(request, timeout=30) as response:
            page = json.load(response)
            count = response.headers.get('x-pagination-count')
            next_page = response.headers.get('x-pagination-next')
        if not isinstance(page, list):
            raise ValueError(f'{endpoint}: expected a JSON list')
        if count is not None:
            count = int(count)
            if count < 0 or (expected is not None and count != expected):
                raise ValueError(f'{endpoint}: result count changed; rerun the report')
            expected = count
        for record in page:
            if not isinstance(record, dict) or type(record.get('id')) is not int:
                raise ValueError(f'{endpoint}: invalid record ID')
            if record.get('project') != project or record['id'] in seen_ids:
                raise ValueError(f'{endpoint}: wrong project or duplicate record; rerun the report')
            seen_ids.add(record['id'])
            records.append(record)
        url = urljoin(url, next_page) if next_page else None
        if url and (urlsplit(url).scheme != 'https'
                    or urlsplit(url).netloc != urlsplit(API).netloc
                    or urlsplit(url).path != urlsplit(API + endpoint).path):
            raise ValueError(f'{endpoint}: unexpected pagination URL')
    if expected is not None and len(records) != expected:
        raise ValueError(f'{endpoint}: incomplete results (expected {expected}, got {len(records)})')
    return records


def count_open(issues, severities):
    counts = {}
    for severity in severities:
        if not isinstance(severity.get('name'), str) or not severity['name'].strip():
            raise ValueError('Missing severity name')
        counts[severity['id']] = 0
    for issue in issues:
        if type(issue.get('is_closed')) is not bool:
            raise ValueError(f"Issue {issue['id']}: missing boolean is_closed")
        if not issue['is_closed']:
            severity = issue.get('severity')
            if type(severity) is not int or severity not in counts:
                raise ValueError(f"Issue {issue['id']}: unknown severity {severity}")
            counts[severity] += 1
    return [(severity['name'], counts[severity['id']]) for severity in severities]


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project', type=int, default=PROJECT,
                        help=f'public Taiga project ID (default: {PROJECT})')
    args = parser.parse_args(argv)
    if args.project <= 0:
        parser.error('--project must be a positive integer')
    try:
        severities = fetch_all('severities', args.project)
        issues = fetch_all('issues', args.project)
        rows = count_open(issues, severities)
    except (OSError, URLError, ValueError) as error:
        print(f'Cannot report Taiga issues: {error}', file=sys.stderr)
        return 1
    print(f'Taiga project: {args.project}')
    print(f'Retrieved (UTC): {datetime.now(timezone.utc).isoformat(timespec="seconds")}')
    print(f'Issues scanned: {len(issues)}')
    print(f'{"Severity":<20} | Open issues')
    print('-' * 34)
    for name, count in rows:
        print(f'{name:<20} | {count}')
    print(f'{"Total":<20} | {sum(count for _, count in rows)}')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
