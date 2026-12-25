# Agent notes

## Releasing

1. Bump `Version` in `mod/manifest.json` and `droiddeck/package/companion.json`; add a `CHANGELOG.md` entry.
2. Merge to `main` and push it to GitHub and Forgejo.
3. Run the **Release** workflow on Forgejo (`.forgejo/workflows/release.yml`). It builds and publishes to both.
