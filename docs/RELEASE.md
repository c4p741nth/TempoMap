# Branches, CI and releases

## Ship a change

1. Open a pull request into `develop`. CI builds and tests the proposed merge on Windows with .NET 10.
2. Open or update the `develop` → `main` pull request. Check **version**, **build-test** and **package**.
   Download the preview ZIP and its SHA-256 from the CI run if you want to try the app before merging.
3. Merge into `main`. Release calculates a version, builds and tests the merged commit, packages it and
   creates a **draft** with the ZIP, checksum and release notes. There is no version commit or bot push.
4. Open **Releases**, edit the draft, review its notes and try the attached ZIP. Leave **Set as a
   pre-release** checked for a test build or clear it for a regular release. Check the latest-release
   setting for a regular release. Press **Publish release** when ready.

The preview is built from the proposed merge. Use the draft to test the exact files users will download.
A new commit in `develop` updates an open main PR. CI runs on pull requests, avoiding a second build
on every push to `develop`.

## Versions

| Build | About and EXE ProductVersion | ZIP name |
| --- | --- | --- |
| Local | `dev` | `TempoMap-dev-win-x64.zip` |
| PR #16 into main | `20261219-preview.16` | `TempoMap-v20261219-preview.16-win-x64.zip` |
| First release of that day | `20261219.0` | `TempoMap-v20261219.0-win-x64.zip` |

The examples use 19 December 2026 in Bangkok (UTC+7, Gregorian calendar). The **version** check
calculates a preview label once per PR run. It reserves no number. Preview artifacts expire after 7 days.

On `main`, the serialized Release job reads all pages of repository tags and releases, including drafts.
It skips a commit already targeted by a dated tag or release, even on a later day. Otherwise it picks the
first unused `vYYYYMMDD.n` for the Bangkok date at calculation time, starting at zero. The draft targets
the exact commit SHA. Opening a draft takes a number even before GitHub creates the tag. The release
artifact is kept for 30 days. Public repositories also get a ZIP attestation.

`tools/bump-version.ps1` calculates values in memory. It never edits the project. Without an inventory
it assumes an empty day, so use the workflow for real allocations. `tools/package-release.ps1` derives
the numeric .NET Version and InformationalVersion from one input and passes both to publish. For example,
`20260102.3` gives `2026.1.2.3` and tag `v20260102.3`. Previews use revision zero with the PR number
in the informational version. Local builds keep their development defaults.

## Local checks

With PowerShell 7 and the .NET 10 SDK, run these commands from the repository root.

```powershell
pwsh tools/release/test-version.ps1
pwsh tools/package-release.ps1
pwsh tools/package-release.ps1 -Info 20261219.0
```

The last command reproduces a version label when run at the matching commit. Local packaging
writes to `artifacts/` by default and does not create a tag or contact GitHub. Self-contained publish
requires the win-x64 runtime packs. The script removes debugging files and unused FFmpeg binaries,
keeps ANGLE, includes README and LICENSE, checks required BASS and ONNX files and the EXE version,
then writes the ZIP and its SHA-256. The Windows executable is unsigned.

## Repository settings

- Require pull requests into `develop` and `main`, require **CI / build-test** for both, and require
  **CI / version** and **CI / package** for `main`. Block force pushes. The check names are unchanged.
- Keep `main` as the default branch. CI uses read access. Only Release requests write access for drafts
  and attestations. The manual Release trigger runs on `main` only.
- The workflows use major version tags for actions. Dependabot checks for updates.

## Troubleshooting

- If an inventory query fails, correct the access or service problem and rerun Release on `main`.
  A failed lookup must never be interpreted as an unused version.
- If a rerun reports an existing release, check the matching tag and draft, including the ZIP and
  checksum. A partial upload may leave a draft. Inspect it before publishing. The workflow never
  overwrites a release, deletes an asset or moves a tag.
- If a published build needs a fix, merge the correction as a new commit for a new version.
- For a NuGet advisory (`NU1901`–`NU1904`), review the affected dependency in `Directory.Packages.props`.

## Project history

The original hosting account was suspended on 2026-10-18 without a stated reason
([E34](PHASE1-STATUS.md)). Use the appeal process for account issues. Keep decompiler output and
third-party beatmaps out of releases. `tools/make_fixtures.py` generates synthetic fixtures.
