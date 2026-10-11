# V1 publication

On October 11, 2026, the user requested cleanup, publication to their private GitHub repository, and consolidation on `main`.

All V1 feature branches were verified as ancestors of the accepted integration history, and `main` was fast-forwarded to include them. The completed feature and integration branches were then removed. The repository is `https://github.com/huuthanh21/lexnip`, with private visibility.

All 46 implementation and cleanup commits were rewritten to use `huuthanh21 <ththanh.work@gmail.com>` for both author and committer. Commit dates and merge relationships were retained. Every original/replacement commit pair was checked for identical source trees. Subsequent publication commits use the same repository-local Git identity. The [history map](v1-history-map.tsv) translates original hashes in the historical tickets and evidence into the published history.

The accepted build's original source revision `b2b703b8cf6f77d66696e5e701fb4bf9ad14ea4e` corresponds to `42bfc7505a79db11ea5441b6fa3469e5a3f74ecf`. Its original bundle, build metadata, and secure connection remain intact. The original hash in that bundle is its historical build identifier; no rebuild or new human acceptance was substituted for the accepted executable.

Cleanup added the root README, corrected obsolete pending/unstarted wording in app and prototype documentation, and included the existing local frontend design skill. The existing local connection-prototype formatter preference for `Estimated CEFR: C1` was retained, and its obsolete assertion was updated. The integrated overlay still displays the CEFR level alone.

Verification after cleanup: Release builds completed with zero warnings/errors, all 76 integrated assertions passed, and all 68 isolated connection assertions passed. Historical Git objects were scanned for credential-shaped content and sensitive filenames without findings. No account credentials, private signing keys, runtime bundles, screenshots, or diagnostic logs were uploaded.

Original-history recovery bundles, a patch for the pre-existing local edit, and a copy of the untracked skill were preserved outside this repository under `C:\Repos\lexnip-backups`. This backup is local and excluded from publication.

The final redundant `direct-lookup` checkout was clean and detached after its branch was verified as merged. The app's managed archive calls continued returning queued without completion. Its diagnostic reports were preserved in the recovery backup, its absolute target was checked against the intended Codex worktree directory, and Git removed the checkout without a forced deletion. `git worktree list` now contains only `C:\Repos\lexnip` on `main`. The accepted runtime bundle and package registration point outside the removed checkout.

## Stable launcher follow-up

The user requested normal startup without a commit hash in the path. Root `Run.cmd` and `Run.ps1` launch the stable `.artifacts/Lexnip` bundle; `Build.ps1` publishes current source in a staging folder before replacing that bundle, retaining one previous build. Startup returns while the app remains in the tray. Rebuilding is explicit with `Run.ps1 -Build`, and a missing build is built on first launch.

The original accepted bundle and obsolete experiment outputs were moved to `C:\Repos\lexnip-backups\launch-cleanup-20261011-173704\legacy-artifacts`. Windows package registration was verified at `.artifacts/Lexnip/app` before moving any old registered location. The accepted executable copy was verified by SHA-256. V1 evidence remains locally in `.artifacts/evidence`; all generated outputs remain ignored by Git. Account storage and the signing identity were preserved.
