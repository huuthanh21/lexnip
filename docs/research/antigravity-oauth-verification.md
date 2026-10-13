# Direct Antigravity OAuth verification

October 13, 2026. This records the implemented Lexnip provider, not the earlier CLI experiment. Google consent completed through Lexnip Dev; its dedicated encrypted credential store was reused for the checks. No CLI credentials were imported, and no API key was used.

Both dev and release bundles built successfully. Connection checks passed 111 assertions using synthetic HTTP/OAuth fixtures. App checks passed 140 assertions and native activation checks; Settings smoke passed without consent or inference. Deployment checks passed 14 assertions with mocked registration. The live tests below made nine real requests using the user's Antigravity allowance. The installed daily-use copy was not updated.

## Direct connection samples

Three definitions used full source/context, Lexnip's system instruction and the shared eight-field definition parser. All streamed meanings and validated completed objects. `went` produced headword `go`; `interesting` remained an adjective entry. Two translations returned only Vietnamese text. Outputs and timings are retained in the ignored `.artifacts/antigravity-oauth-smoke/bin/Development/Debug/net10.0-windows/oauth-smoke.json` fixture report.

| Request | First text | Complete |
| --- | ---: | ---: |
| Definition: went, fresh HTTP client | 4.645 s | 4.793 s |
| Definition: volition | 2.773 s | 3.171 s |
| Definition: interesting | 3.491 s | 3.995 s |
| Translation: went source | — | 2.889 s |
| Translation: volition source | — | 3.744 s |

These are provider-only timings without OCR. The translations included “Anh ấy đã về nhà trước cơn bão.” and “Bằng ý chí kiên định tuyệt đối, người thám tử đã kìm nén được thôi thúc muốn thú tội.” Structural validation and readable output are evidence of operation, not a broad quality evaluation.

## Full app check

`Run.ps1 -NoBuild -Smoke` passed two captured definitions and two clicked translations through the packaged app. It made exactly two capture/OCR operations, made no request on away activation, preserved English definitions and source text during translation, and verified actual Quit cleanup. The raw report is `dist/Lexnip.Dev/app/integrated-smoke.txt`; rebuilds replace it.

| App operation | Time |
| --- | ---: |
| Direct lookup: capture and OCR | 0.288 s |
| Direct lookup: activation to first meaning | 3.270 s |
| Direct lookup: completed definition | 3.612 s |
| Selection: capture and OCR | 0.253 s |
| Selection: selected word to first meaning | 2.202 s |
| Clicked translation in direct mode | 3.772 s |
| Clicked translation in selection mode | 3.599 s |

The prior CLI app run reported 6.101 s direct and 3.197 s selection to first meaning. The new run was faster on the same smoke flow, but these are separate small runs, not a controlled latency distribution. Only one of the two app definition activations met the 3-second target; the direct provider does not reliably meet it yet.

The client request now controls systemInstruction and sends no prior conversation or tools. Tests verify that request construction, while the live responses demonstrate the protocol works for this account. They do not establish absence of Google server instructions or official third-party support; see the [source review](antigravity-oauth-provider.md) and [ADR 0003](../adr/0003-antigravity-oauth-provider.md).
