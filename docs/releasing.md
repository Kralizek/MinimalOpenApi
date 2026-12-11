# Releasing MinimalOpenAPI

MinimalOpenAPI uses a workflow-driven release process. Maintainers start a release from GitHub Actions; the workflow calculates the version, validates the package as a downstream consumer would see it, creates the tag and GitHub Release, and publishes the package.

## Versioning

MinimalOpenAPI follows Semantic Versioning and uses MinVer to derive package versions from Git tags.

Configuration lives in `Directory.Build.props`. Release tags use the `v` prefix. The release workflow uses `calculate-next-version@v0.8` with a minimum version of `1.0.0`, and the selected release version is supplied to the build through `MinVerVersionOverride`.

The workflow supports `major`, `minor`, and `patch` bumps and the `stable`, `alpha`, `beta`, and `rc` channels.

Release-note ranges follow the shared release policy: releases within the same prerelease channel are incremental, while the first release in a new channel and stable releases generate notes from the previous stable release.

## Published package

The repository publishes one package: `MinimalOpenAPI`.

It contains:

- `lib/net10.0/MinimalOpenAPI.dll` and `lib/net11.0/MinimalOpenAPI.dll` for ASP.NET Core runtime services only (no compiler code, no Roslyn or parser dependency);
- the Roslyn generator and bundled parser assemblies under `analyzers/dotnet/cs/`;
- `build/` and `buildTransitive/` targets;
- the NuGet README;
- a portable-PDB symbol package.

`MinimalOpenAPI.Abstractions`, `MinimalOpenAPI.Parser.Yaml`, and `MinimalOpenAPI.Parser.Json` are implementation projects. Their assemblies are bundled inside the main package and are not published independently.

## Prerequisites

- Push access to the repository and permission to run the release workflow from `master`.
- NuGet.org ownership of `MinimalOpenAPI`.
- A NuGet Trusted Publisher configured for `.github/workflows/publish.yml`.

NuGet.org publication uses GitHub Actions OIDC through `nuget/login`; no long-lived NuGet API key is required.

## Preparing a release

Before releasing:

1. Ensure the intended release commit is on `master` and CI is green.
2. Update `CHANGELOG.md` in a release-prep PR: rename `## Unreleased` to the version the workflow will calculate (for example `## 1.2.0`, without a `v` prefix) and add a new, empty `## Unreleased` section above it.
3. Optionally, add a hand-written intro for the release in `.github/release-notes/<version>.md` (for example a summary and a `## Highlights` list) in the same PR. See [Release notes](#release-notes).
4. Move new analyzer diagnostics from `AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md` under the target version when appropriate.
5. Update README/NuGet README examples, feature-support documentation, and known limitations when needed.
6. Close or move issues assigned to the release milestone.

Keep an empty `## Unreleased` section at the top of the changelog.

### Release notes

The GitHub Release notes are composed of up to three parts:

1. an optional, hand-written intro from `.github/release-notes/<version>.md`, used only when a file exists for the exact version being released (for example `.github/release-notes/1.2.0.md`). Use `##` headings such as `## Highlights` so they sit at the same level as the parts below. An empty intro file fails the release;
2. a `## Changelog` heading followed by the `CHANGELOG.md` section for the released version, extracted by [`extract-changelog-section`](https://github.com/Kralizek/github-actions/tree/master/actions/extract-changelog-section);
3. GitHub's generated notes (merged pull requests, contributors and the full changelog link), starting from the channel baseline.

For a **stable** release, the `## <version>` section is required. If it is missing or empty, the workflow fails before building or publishing anything. This catches a forgotten release-prep PR and a version bump that does not match the changelog (for example, choosing `patch` when the changelog says `## 1.2.0`).

For a **prerelease** such as `1.2.0-beta.1`, the workflow uses the first non-empty section among `## 1.2.0-beta.1`, `## 1.2.0` and `## Unreleased`. If none is found, the release contains only the intro (when present) and the generated notes.

A dry run shows the composed intro and changelog notes in the job summary under **Release notes preview**.

`.github/release-notes/1.0.0.md` holds the highlights originally published with `v1.0.0` and is a reference for future intros.

## Release validation

Every workflow-driven release, including a dry run, performs the important release gates before anything is published:

1. extract the release's changelog notes (and fail a stable release without a `## <version>` section) and compose them with the optional release intro;
2. shared restore, format verification, build, and tests;
3. pack `MinimalOpenAPI` with the calculated release version;
4. run `scripts/validate-package.sh` against the produced package;
5. run `bash scripts/test-packed-unions.sh` and `bash scripts/test-packed-reflection-free-json.sh` to test generated union endpoints and reflection-free JSON, including problem responses and schema publishing, against the exact package on .NET 10 and .NET 11;
6. run `bash scripts/test-packed-smoke.sh "$EXPECTED_VERSION"`, also used by the package-consumption workflow. It restores the exact local package into a fresh NuGet cache, builds and publishes the non-union consumer, checks that its published schema is byte-identical and that it has no System.Text.Json 11 dependency, then builds, publishes and exercises the class-library host;
7. fetch and verify `v1.1.0`, then run `bash scripts/test-packed-compatibility.sh` to compile the same v1.1.0 sources against the published baseline and the staged package, each in a fresh NuGet cache. The pinned `dotnet-inspect` comparison rejects breaking changes to the .NET 10 runtime API except removal of the unsupported generator implementation type;
8. run the packed JIT matrix and compiler probe against that same staged package, and the source validation-registration opt-out matrix.

The validation job records SHA-256 hashes before the gates, checks them afterward, and uploads the packages with their checksum manifest. The publication job downloads that exact artifact from the same run and verifies the manifest and package hashes before creating the release. It does not repack.

The package-layout and downstream-consumption checks are MOA-specific release gates. They intentionally remain in this repository rather than in the shared GitHub Actions.

To exercise an integrated 1.2 candidate locally, stage its package as the only `.nupkg` in `artifacts/` and run `bash scripts/test-packed-jit.sh`. This runs the packed consumer with JSON reflection disabled on .NET 10 and .NET 11, with RDG on and off and both framework validation modes. It compares the restored package bytes in a fresh NuGet cache with the staged package. On failure it reports the evidence location, including the configuration, HTTP results and host logs; CI uploads those logs as `jit-certification-failure`. Set `MINIMALOPENAPI_JIT_EVIDENCE_DIR` to retain those logs in a known directory even on success. The HTTP assertions can also be run against another compatible host. This check does not publish a package, trim, or compile the application natively.

`bash scripts/test-packed-native.sh` publishes the same consumer from the same staged package as a Native AOT application and as a trimmed self-contained application for the current platform, on .NET 10 and .NET 11, including the .NET 11 generated-registration opt-out. Native and trimmed publishing enable the Request Delegate Generator, so this exercises the intercepted endpoints. The publish runs with `--warnaserror`, so any trimming, AOT or generator warning fails it. The script then runs the same HTTP assertions against each published binary with both framework validation modes. It needs the platform's Native AOT prerequisites (on Linux, `clang` and `zlib1g-dev`). Evidence works as for the JIT matrix, through `MINIMALOPENAPI_NATIVE_EVIDENCE_DIR`; the package-consumption workflow uploads failing logs as `native-certification-failure`. This is a pull-request gate for the Native AOT work tracked in [#128](https://github.com/Kralizek/MinimalOpenApi/issues/128), not a release gate, and it does not cover class-library layouts.

To inspect the generator pipeline with the same package, install SDKs 10.0.100, 10.0.404 and 11.0.100 and use a new output directory:

```bash
MINIMALOPENAPI_PROBE_PACKAGE="artifacts/MinimalOpenAPI.${VERSION}.nupkg" \
  bash scripts/generator-orchestration-probe.sh artifacts/compiler-probe 10.0.100 10.0.404 11.0.100
```

The probe records the package checksum, compiler versions, MOA027, RDG interceptions and HTTP results. The SDK 10.0.100 consumer is a single-phase control; it builds and serves requests normally, but does not support generated reflection-free JSON contexts.

## Dry run

Use **Actions → Release → Run workflow** and enable `dry_run` to validate a release candidate without publishing it.

Choose the same version bump and release channel you intend to use for the real release.

A dry run calculates the intended version and release-note baseline, extracts the changelog notes, builds, tests, packs, validates the package, and runs the downstream-consumption smoke test. The extracted changelog notes are shown in the job summary, so you can review them before publishing.

A dry run does **not**:

- create or push a Git tag;
- create a GitHub Release;
- publish to GitHub Packages;
- publish to NuGet.org.

## Cutting a prerelease

1. Ensure `master` contains the exact code and release records you want to publish.
2. Open **Actions → Release → Run workflow**.
3. Select the version bump.
4. Select `alpha`, `beta`, or `rc`.
5. Run a dry run first when you want to validate the candidate without publishing.
6. Run the workflow with `dry_run` disabled to publish.

The workflow calculates the prerelease sequence, creates and pushes the immutable version tag, creates a GitHub prerelease with the changelog notes (when available) followed by generated release notes, publishes the package, and attaches the package artifacts to the release.

Do not create the release tag or GitHub Release manually.

## Cutting a stable release

1. Confirm the intended release candidate has been validated.
2. Merge the release-prep PR that renames `## Unreleased` to `## <version>` in `CHANGELOG.md`, together with the final release-record and repository-polish changes.
3. Confirm required checks pass on `master`.
4. Open **Actions → Release → Run workflow**.
5. Select the required version bump and `stable` as the release channel.
6. Run the workflow with `dry_run` enabled and confirm validation succeeds.
7. Run the same workflow again with `dry_run` disabled to publish.

The workflow creates the version tag and GitHub Release and publishes the exact package that passed the release validation.

Do not create the stable tag or GitHub Release manually.

## Publishing destinations

A successful non-dry-run release publishes the same validated package to:

- GitHub Packages;
- the GitHub Release as `.nupkg` and `.snupkg` assets;
- NuGet.org.

GitHub Packages is configured only when publishing. It is not required as a restore source for the repository build.

## Post-release checklist

- [ ] Confirm the GitHub Release and NuGet.org package have the expected version.
- [ ] Confirm the release notes start with the expected `CHANGELOG.md` section and the generated notes use the intended channel baseline.
- [ ] Confirm the `.nupkg` and `.snupkg` assets are attached to the GitHub Release.
- [ ] Confirm symbols and Source Link behavior.
- [ ] Confirm the NuGet README renders correctly.
- [ ] Install the package in a clean .NET 10 ASP.NET Core project.
- [ ] Close the release milestone and completed issues.
- [ ] Keep `## Unreleased` at the top of the changelog.
