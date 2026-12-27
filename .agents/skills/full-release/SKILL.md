---
name: full-release
description: Cut, verify, watch, write release notes for, and publish a GitHub Release for Lexnip. Use when asked to release a new version, ship a release, or finish and publish a draft release.
---

End-to-end release workflow for Lexnip: verify, bump version, tag and push, wait for the Windows Setup build, write user-facing release notes, and publish the GitHub Release.

## Steps

1. **Preflight and version selection**
   - Confirm `git status` is clean on `main` and `gh auth status` succeeds.
   - Read `<Version>` in `src/Lexnip.App/Lexnip.App.csproj` and list recent tags (`git tag -l --sort=-v:refname`).
   - Choose the next semver (`PATCH` for fixes, `MINOR` for compatible features, `MAJOR` for breaking changes) based on commits since the previous tag (`git log <prev-tag>..HEAD --oneline`). If the target tag is already pushed and has a draft release, jump to step 4.
   - Confirm `docs/opencv-third-party-notices.txt` has no unresolved redistribution blockers before publishing.

2. **Verify locally**
   Run the full offline verification suite (all checks run on a hidden desktop by default):
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1 -Development -AgentChecks
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-connection.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-deployment.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Run.ps1 -NoBuild -SettingsSmoke
   ```
   Every command must exit `0` before tagging.

3. **Bump, commit, tag, and push**
   - Update `<Version>` in `src/Lexnip.App/Lexnip.App.csproj` to `<version>`.
   - Commit the bump, create the annotated tag `v<version>`, and push both:
     ```powershell
     git add src/Lexnip.App/Lexnip.App.csproj
     git commit -m "Bump version to <version>"
     git tag -a v<version> -m "Lexnip <version>"
     git push origin main v<version>
     ```

4. **Watch the Windows release workflow**
   - Locate the `release.yml` run triggered by `v<version>`:
     ```powershell
     gh run list --workflow=release.yml --branch v<version> --limit 1 --json databaseId,status,conclusion,url
     ```
   - Watch it to completion:
     ```powershell
     gh run watch <run-id> --exit-status
     ```
   - Confirm the draft release exists and carries `Lexnip-<version>-win-x64-Setup.exe`:
     ```powershell
     gh release view v<version> --json isDraft,assets
     ```

5. **Write release notes and publish**
   - Inspect the previous published release (`gh release view <prev-tag> --json name,body`) to match tone and formatting.
   - Draft concise, user-facing notes covering every user-visible change in `git log <prev-tag>..v<version>` (skip internal refactors, agent skills, and test-only commits):
     - Title: `Lexnip <version>`
     - Body: `## What's new` with a short summary paragraph, focused bullet points using `GLOSSARY.md` terms, and a closing compare link:
       `**Full changelog**: https://github.com/huuthanh21/lexnip/compare/<prev-tag>...v<version>`
   - Write the notes to a temp file, update the draft release, and publish it:
     ```powershell
     gh release edit v<version> --title "Lexnip <version>" --notes-file <temp-notes.md> --draft=false
     ```
   - Remove the temp file and verify the published release (`gh release view v<version> --json isDraft,url,assets`).

## Done when

- All four local verification commands exited `0`.
- `src/Lexnip.App/Lexnip.App.csproj`, `main`, and tag `v<version>` match `<version>` on `origin`.
- The `Windows release` GitHub Actions run for `v<version>` succeeded and attached `Lexnip-<version>-win-x64-Setup.exe`.
- GitHub Release `Lexnip <version>` is published (`isDraft: false`) with user-facing notes and the compare link, and the URL is reported to the user.
