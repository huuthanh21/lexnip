# Native OCR replay corpus

Both PNGs retain their exact 2560 × 1440 native pixels. No fixed interpretation of “2K” is used by the pipeline. `annotations.json` supplies independently transcribed target text, native click coordinates, context and occurrence offsets. Folder rectangles are hand-annotated generous regions around the original glyphs, not detector output.

- `reported-folders.png`: the user's supplied File Explorer failure screenshot, 2026-10-14. Eight folder labels, small light text on dark background, separate columns and leading punctuation. The expected context is the folder label alone; date/type columns remain separate.
- `ordinary.png`: generated from the literal text in `generate.ps1` before preparation changes. Covers an ordinary wrapped paragraph with sentence punctuation, two occurrences of `detective`, contraction, internal hyphen, slash/path components, separated paragraphs, dark/light text and points outside text. The original bitmap is frozen; regeneration is optional and font rasterization may vary by Windows version.

Run after a development build and its normal package registration, with no other desktop checks running:

```powershell
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/ocr-replay"
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/ocr-cpu" -Engine cpu
```

The requested output contains source text. It is opt-in fixture replay only; production captures and ordinary diagnostics never save screenshots or source text. The checker fails on ordinary fixture regressions, writes reported-case outcomes separately, and retains distinct missed-word, wrong-word, wrong-selection, wrong-context, wrong-occurrence and geometry flags. Reported failures are expected baseline evidence, not passing replacement acceptance. Selection returns the same target/context objects used by direct lookup and selection mode.

`baseline/` records Windows OCR through native BGRA pixels with shared GDI HALFTONE enlargement capped at its maximum image size (prepared size is reported). It is not a measurement of replacement accuracy or latency under game load.

Initial annotation corrections before freezing: the hand-counted `well-known` offset was corrected from 51 to 52; folder context was corrected to label-only, respecting the separate date/type columns. No recognition tuning followed these corrections.

`cpu/` records the explicit PP-OCRv6 tiny CPU operation. Initial 1280 / region 0.8 retained two ordinary regions and selected two of eight folder labels; 1920 / 0.8 retained two different ordinary regions and selected none of the eight folder labels. At 1280 / upstream region 0.4, all four ordinary regions and eight folder targets were retained, but two ordinary trailing periods and the leading period in `.artifacts` were lost. The measured 1920 / 0.4 preparation preserves the frozen ordinary text and passes all seven ordinary clicks, contexts and occurrence offsets. All eight reported folder labels are recognized and selected with exact label context and offsets. `.scratch` retains a one-pixel geometry failure against its generous annotation; precise bounds and more complex grouping remain subsequent work. Bitmap 0.2, recognition 0.65, BGR order, native crops and upstream models remain unchanged. These explicit process timings include cold model load but are not game-load latency measurements.

Missing evidence: no real-game screenshot has been supplied. Decorative game fonts, textured backgrounds, modestly tilted text, numbered choices and more wrapped/column layouts still need annotated images. This corpus establishes an initial ordinary-success and actual reported-failure baseline, not the full game acceptance corpus. Runtime resource observations, game latency and final game verification belong to later tickets.
