# Release notes intros

Optional, hand-written introductions for GitHub Releases, one file per version.

When the release workflow publishes version `X.Y.Z` (or a prerelease such as `X.Y.Z-beta.1`) and `.github/release-notes/<version>.md` exists for that exact version, its content is placed at the top of the release notes, above the `## Changelog` section extracted from `CHANGELOG.md` and GitHub's generated `## What's Changed` notes:

```markdown
<intro from .github/release-notes/<version>.md>

## Changelog

### Added
- …

## What's Changed
* …
```

Use `##` headings in the intro (for example `## Highlights`) so they sit at the same level as `## Changelog` and `## What's Changed`. Add the file in the release-prep PR, next to the `CHANGELOG.md` update. An empty file fails the release.

See [`docs/releasing.md`](../../docs/releasing.md) for the full release process.
