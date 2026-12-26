# Release procedure

1. Confirm version, owner, MIT license, public repository name and changelog. The local project has no remote publication step.
2. Run the [tests](TESTING.md) from a clean checkout. For a local release, start with a new output directory.
3. Review the two sample-only screenshots. The desktop test saves `demo-en.png` and `demo-zh.png` under the test output. If the UI changed, refresh `docs` from those images.
4. Run `.\package.ps1`. It reads the two executables from `bin` and creates an unpacked portable folder, a portable ZIP, a source ZIP and SHA256SUMS.txt in `dist`. To use different folders:

```powershell
.\build.ps1 -OutDir C:\dev\check-build -Stress -DesktopTest
.\package.ps1 -Bin C:\dev\check-build -OutputRoot C:\dev\check-release
```

5. Verify both ZIPs. Extract the portable archive and follow the smoke checklist. Extract the source archive to a different directory and build it. The Windows compiler can embed build-specific metadata, so separately compiled executables need not be byte-identical.
6. In the repository, include only the source tree and documentation. Keep binaries, test data generated during builds and archives out of the Git history. Review the workflow and repository permissions before enabling Actions. The included workflow tests Windows builds and packaging only.
7. After maintainer approval, create a GitHub release for the corresponding tag, use the [draft text](RELEASE-v1.0.0.md) and attach the portable ZIP, source ZIP and SHA256SUMS.txt. Test a fresh download. Do not label a release as signed without a verified signature.

## Withdrawal

If a copy can overwrite data, change the source tree, or silently commit mismatched bytes, withdraw affected release assets and document the version and workaround. Keep the issue history and publish a corrected version after regression tests. For a user, closing the program and using an earlier trusted build does not require a settings migration. Do not remove source data or a mixed destination folder when rolling back.
