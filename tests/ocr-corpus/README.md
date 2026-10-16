# Native OCR replay corpus

The frozen PNGs retain their exact 2560 × 1440 native pixels. No fixed interpretation of “2K” is used by the pipeline. `annotations.json` supplies independently transcribed target text, native click coordinates, context and occurrence offsets. Folder rectangles are hand-annotated generous regions around the original glyphs, not detector output.

- `reported-folders.png`: the user's supplied File Explorer failure screenshot, 2026-10-14. Eight folder labels, small light text on dark background, separate columns and leading punctuation. The expected context is the folder label alone; date/type columns remain separate.
- `ordinary.png`: generated from the literal text in `generate.ps1` before preparation changes. Covers an ordinary wrapped paragraph with sentence punctuation, two occurrences of `detective`, contraction, internal hyphen, slash/path components, separated paragraphs, dark/light text and points outside text. The original bitmap is frozen; regeneration is optional and font rasterization may vary by Windows version.
- `paragraphs.png`: generated from the independent literal text in `generate-paragraphs.ps1` and frozen before grouping changes. `paragraphs.annotations.json` records five complete paragraphs and eight selected occurrences across interleaved columns, wrapped numbered choices and a paragraph with varying line lengths. Sentence punctuation, contractions and path text remain exact.
- `geometry.png`: frozen before boundary tuning, with `geometry-annotations.json` covering 23 direct/selection clicks, narrow repeated words, punctuation, compounds, italic text, textured background, a 7-degree line and negative monitor origins. `alignmentBaselineBounds` preserves the noisy-background extents from the ticket02 full-image replay. Pixel inspection corrected two whitespace clicks and physical highlight margins before tuning; regeneration is optional.
- `three-columns.png` and `three-columns-long.png`: frozen final-review regressions for three short prose columns with two and three wrapped lines. Independent annotations cover complete paragraphs and 15 direct/selection clicks. [Column regression instructions](review-fix/README.md) describe the expected grouping.

Run after a development build and its normal package registration, with no other desktop checks running:

```powershell
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/ocr-replay"
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/ocr-cpu" -Engine cpu
& tests/ocr-corpus/check-paragraphs.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/ocr-paragraphs"
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/ocr-geometry" -Engine cpu -Annotations "$PWD/tests/ocr-corpus/geometry-annotations.json"
```

The requested output contains source text. It is opt-in fixture replay only; production captures and ordinary diagnostics never save screenshots or source text. The checker retains distinct missed-word, wrong-word, wrong-selection, wrong-direct, wrong-context, wrong-occurrence and geometry flags. Add `-RequireReportedSuccess` for replacement acceptance of the original folder image; Windows reported failures remain comparison evidence. Replay direct lookup checks actual bounds, and selection checks the same target/context objects with the normal hover margin.

Write generated reports under ignored `.artifacts/`, not this directory. Historical raw reports remain in Git history.

For production and direct-lookup coverage, run:

```powershell
$exe = "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe"
& tests/ocr-corpus/check.ps1 -Executable $exe -Engine auto -RequireReportedSuccess -ReportDirectory "$PWD/.artifacts/ocr-auto"
& tests/ocr-corpus/check-cursor.ps1 -Executable $exe -Engine auto -ReportDirectory "$PWD/.artifacts/cursor-auto"
```

See [GPU recovery and resources](gpu/README.md), [offline bundle checks](release/README.md), [column regression](review-fix/README.md) and the [final benchmark summary](latency/README.md).
