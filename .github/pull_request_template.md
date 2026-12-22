## Summary

<!-- Describe what this pull request changes and why. -->

## Related Issue

<!-- Link any related issue, e.g. Fixes #12 -->

## Type of Change

- [ ] Bug fix (non-breaking change that fixes an issue)
- [ ] New feature (non-breaking change that adds functionality)
- [ ] Performance or safety improvement
- [ ] Documentation / workflow / repository housekeeping

## Safety & Verification Checklist

- [ ] Code follows the rules in `.editorconfig`
- [ ] No sensitive files, certificates (`*.pfx`), or secrets are included
- [ ] Core Windows OS processes remain protected in `ProcessManager`
- [ ] Browser logins, cookies, and bookmarks remain untouched in `CleanupEngine`
- [ ] GitHub Actions CI build passes cleanly on `windows-latest`
