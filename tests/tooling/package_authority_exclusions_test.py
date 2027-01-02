"""Historical authority exclusions must cover archived evidence without touching maintained consumer projects."""

from __future__ import annotations

import re
import subprocess
import unittest
from collections.abc import Callable
from pathlib import Path
from xml.etree import ElementTree


ROOT = Path(__file__).resolve().parents[2]
ARCHIVED_PREFIX = '_bmad-output/implementation-artifacts/tests/owner-delivery-2026-10-08/'
APPROVED_PLATFORM_PREFIX = '_bmad-output/implementation-artifacts/tests/deferred-state-dependencies-2026-11-16/'
APPROVED_PLATFORM_PROJECTS = {
    APPROVED_PLATFORM_PREFIX + path for path in (
        'coordinator-final-dependencies/platform/catalog/20261116T134852Z-668b8b128a6b4ff098a9ce224c0649ed/artifacts/platform-components/catalog-reader/Hexalith.Platform.CatalogBuilder.csproj',
        'coordinator-final-dependencies/platform/local-inputs/Hexalith.Platform/src/Hexalith.Platform.Composition/Hexalith.Platform.Composition.csproj',
        'platform-corrected/platform/catalog/20261116T123849Z-724c847ff7be495aacb4b30f5f9942c3/artifacts/platform-components/catalog-reader/Hexalith.Platform.CatalogBuilder.csproj',
        'platform-corrected/platform/local-inputs/Hexalith.Platform/src/Hexalith.Platform.Composition/Hexalith.Platform.Composition.csproj',
        'platform-final-correction/platform/catalog/20261116T124513Z-deb728e7995344b9a55088ff50964492/artifacts/platform-components/catalog-reader/Hexalith.Platform.CatalogBuilder.csproj',
        'platform-final-correction/platform/local-inputs/Hexalith.Platform/src/Hexalith.Platform.Composition/Hexalith.Platform.Composition.csproj',
    )
}
UNSAFE_EXCLUSION_CHARS_RE = re.compile(r'[*?\[\]\\;]')


def parse_exclusion_entries(text: str) -> list[str]:
    return [
        line.strip()
        for line in text.splitlines()
        if line.strip() and not line.lstrip().startswith('#')
    ]


def load_active_solution_projects(root: Path = ROOT) -> set[str]:
    solution = ElementTree.parse(root / 'Hexalith.Agents.slnx')
    return {
        project.attrib['Path'].replace('\\', '/')
        for project in solution.iter('Project')
    }


def load_tracked_projects(root: Path = ROOT) -> set[str]:
    completed = subprocess.run(
        ['git', '-C', str(root), 'ls-files', '-z', '--', '*.csproj'],
        check=False,
        capture_output=True,
    )
    if completed.returncode != 0:
        raise AssertionError(
            f'git ls-files failed ({completed.returncode}): {completed.stderr.decode("utf-8", "replace")}'
        )
    return {
        entry.decode('utf-8').replace('\\', '/')
        for entry in completed.stdout.split(b'\0')
        if entry
    }


def validate_exclusion_entries(
    entries: list[str],
    *,
    active_projects: set[str],
    tracked_projects: set[str],
    exists: Callable[[str], bool],
) -> set[str]:
    if not entries:
        raise AssertionError('Package authority exclusion list must not be empty.')
    if len(entries) != len(set(entries)):
        raise AssertionError('Package authority exclusions must be unique.')

    for entry in entries:
        if entry.startswith('/') or UNSAFE_EXCLUSION_CHARS_RE.search(entry):
            raise AssertionError(
                f"Package authority exclusion '{entry}' must be a literal repository-relative path without wildcards, backslashes, or semicolons."
            )
        segments = entry.split('/')
        if any(segment in ('', '.', '..') for segment in segments):
            raise AssertionError(
                f"Package authority exclusion '{entry}' must not contain empty, '.', or '..' path segments."
            )
        if not entry.endswith('.csproj'):
            raise AssertionError(
                f"Package authority exclusion '{entry}' must name a .csproj file."
            )
        if entry in active_projects:
            raise AssertionError(
                f"Package authority exclusion '{entry}' must not target an active solution project."
            )
        if not (entry.startswith(ARCHIVED_PREFIX) or entry in APPROVED_PLATFORM_PROJECTS):
            raise AssertionError(
                f"Package authority exclusion '{entry}' falls outside the approved archived prefix and Platform snapshots."
            )
        if not exists(entry):
            raise AssertionError(
                f"Package authority exclusion '{entry}' references a missing file."
            )
        if entry not in tracked_projects:
            raise AssertionError(
                f"Package authority exclusion '{entry}' must name a Git-tracked .csproj file."
            )

    non_archived = {entry for entry in entries if not entry.startswith(ARCHIVED_PREFIX)}
    if non_archived != APPROVED_PLATFORM_PROJECTS:
        raise AssertionError(
            'Non-archived exclusions must match the six exact approved Platform snapshots.'
        )

    if not active_projects.issubset(tracked_projects):
        missing_active = sorted(active_projects - tracked_projects)
        raise AssertionError(f'Active solution projects are not tracked in Git: {missing_active}')

    remaining = tracked_projects - set(entries)
    if remaining != active_projects:
        extra = sorted(remaining - active_projects)
        missing = sorted(active_projects - remaining)
        raise AssertionError(
            'Whole-repository validation must evaluate all and only the active solution projects. '
            f'Unexcluded non-solution projects ({len(extra)}): {extra[:5]}; '
            f'excluded active projects ({len(missing)}): {missing}.'
        )
    return remaining


class PackageAuthorityExclusionTests(unittest.TestCase):
    def test_only_exact_archived_projects_are_excluded(self) -> None:
        entries = parse_exclusion_entries((ROOT / 'eng/package-authority-exclusions.txt').read_text())
        active = load_active_solution_projects()
        tracked = load_tracked_projects()

        self.assertEqual(len(active), 12)
        remaining = validate_exclusion_entries(
            entries,
            active_projects=active,
            tracked_projects=tracked,
            exists=lambda entry: (ROOT / entry).is_file(),
        )
        self.assertEqual(remaining, active)
        self.assertFalse(active.intersection(entries))
        archived_entries = [entry for entry in entries if entry.startswith(ARCHIVED_PREFIX)]
        self.assertEqual(len(archived_entries), 94)
        for project in active:
            with self.subTest(project=project):
                self.assertNotIn('_bmad-output', (ROOT / project).read_text())

    def _baseline_valid_inputs(self) -> tuple[list[str], set[str], set[str]]:
        active = load_active_solution_projects()
        tracked = load_tracked_projects()
        entries = sorted(tracked - active)
        return entries, active, tracked

    def test_rejects_active_solution_project_in_exclusions(self) -> None:
        entries, active, tracked = self._baseline_valid_inputs()
        active_project = sorted(active)[0]
        with self.assertRaisesRegex(AssertionError, 'active solution project'):
            validate_exclusion_entries(
                [*entries, active_project],
                active_projects=active,
                tracked_projects=tracked,
                exists=lambda entry: (ROOT / entry).is_file(),
            )

    def test_rejects_wildcards_and_path_traversal_segments(self) -> None:
        entries, active, tracked = self._baseline_valid_inputs()
        invalid_entries = [
            ARCHIVED_PREFIX + '*.csproj',
            ARCHIVED_PREFIX + 'review-corrections/focused-sdk-harnes?.csproj',
            ARCHIVED_PREFIX + 'review-corrections/focused-sdk-harnes[s].csproj',
            ARCHIVED_PREFIX + '../../../../src/Hexalith.Agents/Hexalith.Agents.csproj',
            ARCHIVED_PREFIX + './review-corrections/focused-sdk-harness.csproj',
            ARCHIVED_PREFIX + '/review-corrections/focused-sdk-harness.csproj',
            '/' + ARCHIVED_PREFIX + 'review-corrections/focused-sdk-harness.csproj',
            ARCHIVED_PREFIX.replace('/', '\\') + 'review-corrections\\focused-sdk-harness.csproj',
            ARCHIVED_PREFIX + 'review-corrections/focused-sdk-harness.csproj;src/Hexalith.Agents/Hexalith.Agents.csproj',
        ]
        for bad_entry in invalid_entries:
            with self.subTest(bad_entry=bad_entry):
                with self.assertRaises(AssertionError):
                    validate_exclusion_entries(
                        [*entries, bad_entry],
                        active_projects=active,
                        tracked_projects=tracked | {bad_entry},
                        exists=lambda _entry: True,
                    )

    def test_rejects_missing_file_under_approved_prefix(self) -> None:
        entries, active, tracked = self._baseline_valid_inputs()
        missing = ARCHIVED_PREFIX + 'nonexistent/Missing.csproj'
        with self.assertRaisesRegex(AssertionError, 'missing file'):
            validate_exclusion_entries(
                [*entries, missing],
                active_projects=active,
                tracked_projects=tracked | {missing},
                exists=lambda entry: (ROOT / entry).is_file(),
            )

    def test_rejects_paths_outside_approved_prefix_or_platform_allowlist(self) -> None:
        entries, active, tracked = self._baseline_valid_inputs()
        unapproved_entries = [
            '_bmad-output/implementation-artifacts/tests/unapproved-archive/Extra.csproj',
            APPROVED_PLATFORM_PREFIX + 'unapproved-snapshot/Extra.csproj',
            'tools/Unauthorized.csproj',
        ]
        for bad_entry in unapproved_entries:
            with self.subTest(bad_entry=bad_entry):
                with self.assertRaisesRegex(AssertionError, 'outside the approved'):
                    validate_exclusion_entries(
                        [*entries, bad_entry],
                        active_projects=active,
                        tracked_projects=tracked | {bad_entry},
                        exists=lambda _entry: True,
                    )

        dropped_platform = sorted(APPROVED_PLATFORM_PROJECTS)[0]
        with self.assertRaisesRegex(AssertionError, 'six exact approved Platform snapshots'):
            validate_exclusion_entries(
                [entry for entry in entries if entry != dropped_platform],
                active_projects=active,
                tracked_projects=tracked - {dropped_platform},
                exists=lambda entry: (ROOT / entry).is_file(),
            )

    def test_rejects_non_csproj_duplicate_empty_and_unexcluded_non_solution_projects(self) -> None:
        entries, active, tracked = self._baseline_valid_inputs()
        non_csproj = ARCHIVED_PREFIX + 'review-corrections/focused-sdk-Directory.Build.props'
        with self.assertRaisesRegex(AssertionError, r'\.csproj'):
            validate_exclusion_entries(
                [*entries, non_csproj],
                active_projects=active,
                tracked_projects=tracked | {non_csproj},
                exists=lambda entry: (ROOT / entry).is_file(),
            )

        with self.assertRaisesRegex(AssertionError, 'unique'):
            validate_exclusion_entries(
                [*entries, entries[0]],
                active_projects=active,
                tracked_projects=tracked,
                exists=lambda entry: (ROOT / entry).is_file(),
            )

        with self.assertRaisesRegex(AssertionError, 'must not be empty'):
            validate_exclusion_entries(
                [],
                active_projects=active,
                tracked_projects=tracked,
                exists=lambda entry: (ROOT / entry).is_file(),
            )

        archived_entry = next(entry for entry in entries if entry.startswith(ARCHIVED_PREFIX))
        with self.assertRaisesRegex(AssertionError, 'Unexcluded non-solution projects'):
            validate_exclusion_entries(
                [entry for entry in entries if entry != archived_entry],
                active_projects=active,
                tracked_projects=tracked,
                exists=lambda entry: (ROOT / entry).is_file(),
            )


if __name__ == '__main__':
    unittest.main()
