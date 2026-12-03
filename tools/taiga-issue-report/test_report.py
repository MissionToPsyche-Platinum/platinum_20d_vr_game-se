"""Offline checks for complete counts and failure behavior (TG-379)."""

from contextlib import redirect_stderr, redirect_stdout
import io
import json
import unittest
from unittest.mock import patch
from urllib.error import HTTPError, URLError

import report


def response(records, **headers):
    result = io.BytesIO(json.dumps(records).encode())
    result.headers = headers
    return result


def issue(identifier, closed=False, severity=1):
    return dict(id=identifier, project=report.PROJECT,
                is_closed=closed, severity=severity)


SEVERITIES = [dict(id=1, name='Minor', project=report.PROJECT),
              dict(id=2, name='Critical', project=report.PROJECT)]


class ReportTests(unittest.TestCase):
    def run_main(self, responses):
        stdout, stderr = io.StringIO(), io.StringIO()
        with patch.object(report, 'urlopen', side_effect=responses), \
                redirect_stdout(stdout), redirect_stderr(stderr):
            code = report.main([])
        return code, stdout.getvalue(), stderr.getvalue()

    def test_multiple_pages_closed_exclusion_and_zero_category(self):
        next_url = report.API + f'issues?project={report.PROJECT}&page=2'
        code, out, err = self.run_main([
            response(SEVERITIES[:1], **{'x-pagination-count': '2',
                     'x-pagination-next': report.API + f'severities?project={report.PROJECT}&page=2'}),
            response(SEVERITIES[1:], **{'x-pagination-count': '2'}),
            response([issue(10), issue(11, closed=True)],
                     **{'x-pagination-count': '3', 'x-pagination-next': next_url}),
            response([issue(12)], **{'x-pagination-count': '3'}),
        ])
        self.assertEqual((code, err), (0, ''))
        self.assertIn('Issues scanned: 3', out)
        self.assertIn('Minor                | 2', out)
        self.assertIn('Critical             | 0', out)
        self.assertIn('Total                | 2', out)

    def test_empty_and_all_closed_projects(self):
        for issues in ([], [issue(10, closed=True)]):
            with self.subTest(issues=issues):
                code, out, err = self.run_main([response(SEVERITIES), response(issues)])
                self.assertEqual((code, err), (0, ''))
                self.assertIn('Total                | 0', out)

    def test_incomplete_duplicate_and_malformed_data_fail_without_report(self):
        bad_flag = issue(10)
        del bad_flag['is_closed']
        for bad_response in (
            lambda: response([issue(10)], **{'x-pagination-count': '2'}),
            lambda: response([issue(10), issue(10)]),
            lambda: response([issue(10, severity=99)]),
            lambda: response([bad_flag]),
            lambda: response({'detail': 'unexpected response'}),
        ):
            with self.subTest(case=bad_response):
                code, out, err = self.run_main([response(SEVERITIES), bad_response()])
                self.assertEqual((code, out), (1, ''))
                self.assertIn('Cannot report Taiga issues:', err)

    def test_request_errors_and_bad_json(self):
        bad_json = io.BytesIO(b'not JSON')
        bad_json.headers = {}
        for error in (URLError('offline'), TimeoutError('timed out'),
                      HTTPError(report.API, 403, 'Forbidden', {}, None), bad_json):
            with self.subTest(error=error):
                code, out, err = self.run_main([error])
                self.assertEqual((code, out), (1, ''))
                self.assertIn('Cannot report Taiga issues:', err)

    def test_pagination_cycle_and_changed_total(self):
        first_url = report.API + f'issues?project={report.PROJECT}'
        for headers in ({'x-pagination-next': first_url},
                        {'x-pagination-next': 'https://example.com/issues'}):
            code, out, err = self.run_main([
                response(SEVERITIES), response([issue(10)], **headers)])
            self.assertEqual((code, out), (1, ''))
            self.assertIn('pagination URL', err)
        code, out, err = self.run_main([
            response(SEVERITIES),
            response([issue(10)], **{'x-pagination-count': '2',
                     'x-pagination-next': first_url + '&page=2'}),
            response([issue(11)], **{'x-pagination-count': '3'}),
        ])
        self.assertEqual((code, out), (1, ''))
        self.assertIn('result count changed', err)


if __name__ == '__main__':
    unittest.main()
