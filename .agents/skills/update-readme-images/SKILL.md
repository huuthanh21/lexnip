---
name: update-readme-images
description: Regenerate README definition overlay screenshots (docs/images/lookup.webp and docs/images/context-translation.webp) from Lexnip's live Direct2D renderer after overlay UI changes or when asked to refresh README images.
---

Regenerates `docs/images/lookup.webp` and `docs/images/context-translation.webp` directly through Lexnip's real `DefinitionOverlay` renderer, then verifies visual quality and README copy alignment.

## Steps

1. **Generate the images** from the repository root:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/update-readme-images.ps1
   ```

   Pass `-NoBuild` only when `dist/Lexnip.Dev/app/Lexnip.Dev.dll` is already up to date with the latest `src/Lexnip.App/` edits. Optional switches in `scripts/update-readme-images.ps1` control `-Theme` (`Light` or `Dark`), `-Scale`, `-CollapsedVietnamese`, `-AccentHex`, `-PanelRight`, `-PanelBottom`, and `-GameImage`.

   If `DefinitionOverlay` internal member names changed and reflection fails, update `scripts/update-readme-images.cs` to match the current overlay fields/methods and re-run until exit code `0`.

2. **Visually inspect both outputs** by reading `docs/images/lookup.webp` and `docs/images/context-translation.webp` directly. Check every item:
   - `lookup.webp`: the overlay sits cleanly above the highlighted `eyrie.` without covering Gorlack's dialogue, clipping corners, or leaving `#FF00FF` color-key fringes.
   - `context-translation.webp`: the paired English quote and Vietnamese **context translation** card display both word highlights (`eyrie` and `tổ`) cleanly with transparent rounded corners.
   - All visible typography, badges, tabs, spacing, and footer chrome match the current `DefinitionOverlay` design.

   Adjust script arguments or the sample `WordDefinition` in `scripts/update-readme-images.cs` and re-run until both images pass inspection.

3. **Sync README copy**: Read `README.md` (and `docs/images/README.md` if the base screenshot or sample changed). Update any UI control names, interaction steps, or image alt text that diverged from the rendered overlay.

## Done when

- `docs/images/lookup.webp` and `docs/images/context-translation.webp` are freshly generated from the current `DefinitionOverlay` build and visually verified.
- `README.md` accurately names the visible controls and flow shown in both images.
- `git status` shows no stray temporary PNG/JPG or build scratch files in the repository.
