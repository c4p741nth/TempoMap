**TempoMap {tag}** - timing editor for osu! by C4P741N. Windows x64, self-contained: unzip, run `TempoMap.exe`; no .NET install is needed.

- SHA-256 of the zip: `{sha256}`
- GitHub Actions built commit {commit}. To build the same version locally, run `pwsh tools/package-release.ps1 -Info {info}` at that commit.
- Check that the zip is the one this repository built: `gh attestation verify TempoMap-{tag}-win-x64.zip --repo {repo}`.
- The program is not code-signed, so Windows SmartScreen may ask once; the source is in this repository (MIT). Audio goes through BASS by un4seen (free for non-commercial use).
