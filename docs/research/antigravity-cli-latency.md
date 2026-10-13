# Antigravity CLI latency versus current Lexnip

Measured 2026-10-13 (Asia/Saigon). Real requests used each provider's existing account authorization. No separately billed Gemini API configuration was used. No Lexnip production source, provider selection, or application settings were changed.

## Finding

The warmed Antigravity CLI with streamed, prompt-generated JSON was faster than the current ChatGPT definition path in this run: median first meaning fell from 3.17 s to 2.34 s (26.2% lower latency); median validated completion fell from 4.67 s to 2.58 s (44.7% lower latency). It is a plausible latency improvement if a CLI process is kept running, but it does **not** establish reliable compliance with the 3-second activation-to-meaning target. Fresh CLI launches are too slow; even the warm path had a 4.65 s provider-only outlier.

## Matched warm comparison

These are the same ten lookup targets and contexts: five sentences and five paragraphs. Both sides had already served their first request within each context group.

| Configuration | Requests | Median first meaning | Median complete result | First meaning range | First meaning ≤3 s |
| --- | ---: | ---: | ---: | --- | ---: |
| Current ChatGPT: GPT-6-Luna / none | 10 | 3.17 s | 4.67 s | 2.30 s–8.73 s | 3/10 |
| Antigravity: Gemini 3.8 Flash Low / low, persistent streamed JSON | 10 | 2.34 s | 2.58 s | 2.08 s–4.65 s | 9/10 |

For a less permissive proxy for readable meaning, requiring 24 decoded definition characters gives medians of 3.26 s for ChatGPT and 2.35 s for Antigravity; 2/10 and 9/10 respectively reached that mark within 3 seconds. This remains an objective display metric, not a guarantee that a complete sense explanation was visible.

| Configuration | Requests | Median first meaning | Median complete result | First meaning range | First meaning ≤3 s |
| --- | ---: | ---: | ---: | --- | ---: |
| ChatGPT, warm sentences | 5 | 3.16 s | 4.55 s | 2.30 s–3.51 s | 2/5 |
| Antigravity streamed JSON, warm sentences | 5 | 2.39 s | 2.62 s | 2.08 s–2.59 s | 5/5 |
| ChatGPT, warm paragraphs | 5 | 3.29 s | 4.87 s | 3.00 s–8.73 s | 1/5 |
| Antigravity streamed JSON, warm paragraphs | 5 | 2.29 s | 2.54 s | 2.11 s–4.65 s | 4/5 |

## Other Antigravity configurations

| Configuration | Requests | Median first meaning | Median complete result | First meaning range | First meaning ≤3 s |
| --- | ---: | ---: | ---: | --- | ---: |
| Fresh process, CLI-enforced schema, sentences | 3 | 6.39 s | 6.39 s | 6.07 s–6.84 s | 0/3 |
| Persistent warm, CLI-enforced schema, sentences | 5 | 3.18 s | 3.18 s | 2.74 s–3.96 s | 1/5 |
| Fresh process, prompt-generated JSON, sentences | 3 | 5.13 s | 5.36 s | 4.87 s–6.61 s | 0/3 |
| First turn of persistent streamed JSON, sentence + paragraph | 2 | 6.26 s | 6.62 s | 5.28 s–7.24 s | 0/2 |

The CLI initialization event arrived 2.6–4.4 seconds after process creation in the prompt-generated JSON runs. A persistent process eliminated that per-lookup startup delay. CLI-enforced schema results arrived in a single response batch in these samples; prompt-generated JSON exposed definition text before the remaining metadata. All 24 completed Antigravity definitions and all 15 ChatGPT definitions passed the expected field/word validation.

## Method and limits

- Antigravity CLI version 1.3.3; explicitly selected `gemini-3.8-flash-low` and `--effort low`; official account sign-in. The subscription tier itself was not inspected. Antigravity finished before the ChatGPT measurements; requests within each provider ran sequentially.
- ChatGPT used the actual `Lexnip.Connection.ChatGptConnection.DefineAsync` implementation, existing Lexnip account grant, exact production model `gpt-6-luna` and reasoning effort `none`. One reusable connection per context group matches a running app's HTTP connection reuse; process/build startup was excluded.
- Both used the production definition instructions extracted from `WordDefinition.cs`, the same synthetic lookup targets, complete source contexts, and seven-field output requirements. Antigravity's prompt-generated JSON adds an explicit JSON schema/ordering instruction and performs validation after generation. The CLI's enforced schema needed the CEFR enum restriction removed from the wire schema because Gemini rejected null inside enum; the allowed CEFR values were still checked in the benchmark validator.
- First meaning uses the production `DefinitionStream` convention: the first nonempty decoded definition text. The CLI schema mode sorted fields and added internal tool fields; meaning was recorded at the validated terminal result when its raw response could not be consumed by that decoder. Completion means validated terminal result, not process exit.
- Every timer includes provider authentication/credential work and request latency. Fresh CLI timing additionally includes process startup; warm CLI timing starts immediately before sending the next prompt. Monotonic local clocks were used. CLI cumulative `duration_seconds` and usage counters were not treated as per-turn latency.
- Capture, OCR, overlay layout, and drawing are **excluded** on both sides. The production 3,000 ms check starts before capture in `LookupController.ActivateAsync`; therefore under-3-second provider results are necessary but insufficient for the complete app target. Antigravity's median leaves about 0.66 seconds for those steps; its slowest request already exceeds the entire budget.
- CLI persistent turns share conversation history; current ChatGPT requests are stateless. Different fixture words prevent identical-answer reuse, but warmed CLI context is not equivalent to a fresh independent lookup. Longer-lived session behavior, cancellation, and context contamination have not been evaluated.
- Ten matched warm samples per provider are a feasibility sample, not a reliable tail-latency estimate. Different models and formatting methods were used because the question is about the best tested Antigravity route versus the existing setup. Definition quality was checked for format and contextual plausibility, not formally graded. Pro models, sentence translation, and end-to-end UI latency were not benchmarked.

## Per-fixture warm results

| Context | Word | ChatGPT first / complete | Antigravity first / complete |
| --- | --- | ---: | ---: |
| Sentence | wry | 3.16 s / 4.56 s | 2.59 s / 2.87 s |
| Sentence | tenuous | 3.17 s / 4.55 s | 2.39 s / 2.62 s |
| Sentence | unfazed | 2.88 s / 4.50 s | 2.24 s / 2.29 s |
| Sentence | faltered | 3.51 s / 10.24 s | 2.08 s / 2.26 s |
| Sentence | resolute | 2.30 s / 3.56 s | 2.42 s / 2.67 s |
| Paragraph | elusive | 8.73 s / 9.99 s | 2.29 s / 2.54 s |
| Paragraph | dissonance | 3.00 s / 3.94 s | 2.18 s / 2.28 s |
| Paragraph | precarious | 3.00 s / 4.77 s | 2.54 s / 2.69 s |
| Paragraph | resigned | 4.07 s / 5.71 s | 2.11 s / 2.31 s |
| Paragraph | acquiesced | 3.29 s / 4.87 s | 4.65 s / 4.85 s |

## Reproduction and evidence

Local evidence is retained in the Git-ignored `.artifacts/antigravity-latency/` directory: `benchmark.mjs`, `fixtures.json`, sanitized timing/event JSON, and `chatgpt/Benchmark.csproj`. Synthetic definitions are saved; account identifiers and credentials are not exported. The CLI binary is in the temporary `lexnip-antigravity-benchmark/bin/` directory, and official account credentials remain managed by the CLI.

Run from the repo in this order (uses account allowances):

```powershell
node .artifacts/antigravity-latency/benchmark.mjs
node .artifacts/antigravity-latency/benchmark.mjs gemini-3.8-flash-low flash-prompt-json prompt-json
node .artifacts/antigravity-latency/benchmark.mjs gemini-3.8-flash-low flash-paragraph prompt-json 9 0 6
$dotnetExe = & ./scripts/dotnet.ps1
& $dotnetExe run --project .artifacts/antigravity-latency/chatgpt/Benchmark.csproj -c Release -- C:/Repos/lexnip/.artifacts/antigravity-latency
node .artifacts/antigravity-latency/report.mjs
```

Official protocol references: [CLI installation/authentication](https://antigravity.google/docs/cli/install/), [headless output and persistent stdin sessions](https://antigravity.google/docs/cli/headless/). Integration permission is a separate question covered by the [earlier feasibility note](antigravity-provider-feasibility.md); this experiment does not make a provider integration decision or reopen ADR 0001.
