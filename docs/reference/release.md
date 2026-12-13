> 🇫🇷 [Version française](../fr/reference/release.md)

# Release

Orkeon Studio is released from this repository, on its own version: `VersionPrefix` in `src/Directory.Build.props`, the single source of truth, plus a `VersionSuffix` element added there for a pre-release only. The `orkeon` CLI is released by [Orkeon](https://github.com/Orkeon/orkeon) and installed separately: Studio never bundles it.

## Artifacts

Each archive holds a single top-level folder, `orkeon-studio-<version>-<rid>/`; the paths below are relative to it.

| Asset | Built by | Contents |
|---|---|---|
| `orkeon-studio-<version>-win-x64.zip` | `scripts/package-studio.sh` | `bin\orkeon-studio.cmd`, `libexec\orkeon-studio\` (the WPF app, `Orkeon.Studio.exe`). |
| `orkeon-studio-<version>-win-x64.msi` | `scripts/build-msi.ps1` | The zip's tree, per user, in `%LOCALAPPDATA%\Programs\Orkeon Studio`, plus an "Orkeon Studio" Start-menu shortcut. No `PATH` entry. |
| `orkeon-studio-<version>-linux-x64.tar.gz` | `scripts/package-studio.sh` | `bin/orkeon-studio-config`, `bin/orkeon-studio-run`, `libexec/<app>/` (identical files hard-linked, stored once). |
| `SHA256SUMS` | `scripts/package-studio.sh` (archives), `scripts/build-msi.ps1` (the MSI's line, in `SHA256SUMS.msi`), merged by the `release` job | One line per asset. |

Every archive also carries a `README.md` written for its RID (its launchers, the `orkeon` CLI prerequisite and where Studio looks for it, how to install), the repository's `LICENSE.md`, `NOTICE.md` and `THIRD-PARTY-NOTICES.md`, `VERSION`, and under `licenses/<pack>/` the license and notices of the .NET runtime packs it bundles. Each app is published self-contained (`--self-contained true`), untrimmed (`PublishTrimmed=false`) and not single-file, the flags Orkeon used for Studio. The MSI's `UpgradeCode` (`installers/msi/Package.wxs`) is generated once and never changed: it is how an upgrade recognizes an earlier Orkeon Studio. The MSI `ProductVersion` drops the suffix; the full version stays in the file name and in the Add/Remove Programs comment. Since the pre-releases and the final release of one x.y.z share that `ProductVersion`, the MSI allows same-version upgrades: any of them replaces another, an older pre-release included, without the downgrade message. The MSI is not signed: SmartScreen warns on its first run.

## The workflow

`.github/workflows/release.yml` runs on a `v*` tag (and on `workflow_dispatch`, without the publication):

1. `build-test`: refuses a tag that is not `v` + the props version, refuses a tag while Studio builds against an untagged Orkeon (`OrkeonSourceRef` set in `Directory.Packages.props`, or the temporary `orkeon-dev-feed` source in `nuget.config`), checks that comments carry no accented letter, clones the Orkeon tag `v<OrkeonVersion>` (shallow, `--filter=blob:none`; the commit `OrkeonSourceRef` names when it is set, as `ci.yml` does too) for the drift tests, then builds with `-warnaserror` and runs the tests, as `ci.yml`'s Linux job does; `ci.yml`'s Windows job `build-wpf` has no counterpart here, the WPF app being compiled for Windows by `package` and run on Windows by `msi`.
2. `package` (Ubuntu): `scripts/package-studio.sh` cross-publishes both RIDs; the WPF project sets `EnableWindowsTargeting`. Steps 3 and 4 then run side by side, and `release` waits for both.
3. `smoke-linux` (Ubuntu): checks the archives against `SHA256SUMS`, then `scripts/smoke-studio-linux.sh` extracts the tarball and checks that both terminal apps answer `--version` with no terminal attached (on a tag, with the tag's version) and that the Windows app's launchers (`bin/orkeon-studio`, `bin/orkeon-studio.cmd`) are not in it.
4. `msi` (Windows): `scripts/smoke-studio-windows.ps1` runs `orkeon-studio.cmd --smoke-exit` on the extracted zip (the window opens, renders and closes with exit code 0), `scripts/build-msi.ps1` builds the MSI with WiX v5, which is then installed (its Add/Remove Programs entry and its Start-menu shortcut checked, `orkeon-studio.cmd --smoke-exit` run again from the install folder) and uninstalled (payload, shortcut and Add/Remove Programs entry checked gone).
5. `release` (tag only): every asset is checked against `SHA256SUMS`, then attached to a **draft** GitHub Release (a draft a failed run left is deleted and created again; a Release already published fails the job: tag a new version), marked prerelease when the version has a suffix. The draft is published by hand.

## Cutting a release

1. Set `VersionPrefix` (and a `VersionSuffix` for a pre-release) in `src/Directory.Build.props` and move the `Unreleased` section of `CHANGELOG.md` under that version, in a pull request. While Studio builds against an untagged Orkeon, that pull request also moves `OrkeonVersion` to an Orkeon tag and removes `dev-feed/`, `OrkeonSourceRef` and the `orkeon-dev-feed` source: `build-test` refuses a tag while `OrkeonSourceRef` or that source remains.
2. Once merged, tag the merge commit `v<version>` and push the tag.
3. When the workflow is green, review the draft Release and publish it.

## Packaging locally

```bash
./scripts/package-studio.sh --rids linux-x64      # artifacts/release/orkeon-studio-<version>-linux-x64.tar.gz
./scripts/smoke-studio-linux.sh artifacts/release/orkeon-studio-*-linux-x64.tar.gz
```

`package-studio.sh` needs `python3`: it copies the license and notices of the runtime packs a publish bundles, found in `NUGET_PACKAGES`, `<repo>/packages` or `~/.nuget/packages`, and stops if one is missing. The first publish for a RID restores its runtime packs. `--no-restore` skips that restore when each project was already restored with the same `-r <rid>` and `-p:SelfContained=true`. The MSI builds on Windows only, under PowerShell 7: `pwsh scripts/build-msi.ps1 -StageDir <the single top-level folder of the extracted zip>` restores WiX from `.config/dotnet-tools.json` and writes the MSI and its `SHA256SUMS.msi` line to `artifacts\release` (`-OutDir` to change it).
