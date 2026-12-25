# Agent notes

## Releasing

Manual, no CI: the builds need the proprietary game DLLs in `refs/` and `droiddeck/refs/`, which must not go in the
public repo.

1. Bump `Version` in `mod/manifest.json` and `droiddeck/package/companion.json`; add a `CHANGELOG.md` entry.
2. `cd mod && dotnet build -c Release`
3. Zip a `SVDualScreen/` folder holding only `DualScreen.dll` (from `mod/bin/Release/net10.0/`) and `manifest.json` into `SVDualScreen-<version>.zip` (`*.zip` is gitignored).
4. Build the Droid Deck package as in `droiddeck/README.md`. It is the second release asset.
5. After merging to `main`: tag `v<version>`, push the tag to `origin` and `forgejo`, then
   `gh release create v<version> SVDualScreen-<version>.zip droiddeck/dist/svdualscreen-<version>.ddcompanion -t "SVDualScreen <version>" -R amn-96/StardewValley-DualScreen`
   (add `--prerelease` for a beta).
