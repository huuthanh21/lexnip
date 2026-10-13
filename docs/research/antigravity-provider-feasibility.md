# Antigravity provider feasibility

Checked 2026-10-11 against official Google documentation. No implementation or authenticated feasibility test performed.

## Recommendation

Adding a Google provider is reasonable, but use the **Gemini Developer API** for Lexnip's word definitions and sentence translations. Do not implement direct consumer Antigravity OAuth/token reuse. The published terms explicitly restrict third-party access; the official SDK uses an API key rather than documenting access to Google AI Pro/Ultra subscription entitlement. An official CLI bridge is technically possible, but its use as a provider inside Lexnip needs clarification from Google because the headless documentation and third-party-access restriction do not establish a clear exemption for this application. Sources and distinctions follow.

**Scope update, 2026-10-13:** The user excludes separately billed API access and requested a CLI latency check before any provider implementation. The [real CLI benchmark and comparison with current ChatGPT](antigravity-cli-latency.md) found the warm, streamed JSON route faster in a small matched sample, while fresh launches were too slow and reliable compliance with the complete 3-second app target remains unproven. The earlier Gemini API recommendation is outside the user's current requirements; no integration decision has been made.

## Products, entitlement, and access

| Route | What Google documents | Implication for Lexnip |
| --- | --- | --- |
| Individual Antigravity | Google AI Pro/Ultra increase Antigravity quotas and allow purchased AI credits for overages. Free accounts have a weekly quota. | Subscription benefits are described for Antigravity product use, not as a documented general inference entitlement for third-party apps. [Plans](https://antigravity.google/docs/plans) |
| Antigravity SDK | Official Python agent runtime (`google-antigravity`); quickstart sets `GEMINI_API_KEY`. Enterprise configuration uses `vertex=True`, project/location, and Google Cloud credentials against `aiplatform.googleapis.com`. | Official programmatic access exists. The documented SDK authentication does not use the consumer subscription. It also adds an agent runtime and Python dependency that simple text lookup does not require. [SDK overview](https://antigravity.google/docs/sdk/overview/) |
| Antigravity CLI | Official `agy` runs natively on Windows, can sign in with a personal Google Account, and caches credentials in the OS secure keyring. API-key mode instead sends requests directly to Gemini API without an account session. | A native CLI exists; lack of Windows support is not a blocker. API-key mode is a distinct authentication route. [Installation and auth](https://antigravity.google/docs/cli/install/) |
| CLI headless mode | `agy -p` supports text, JSON, streaming JSON, and JSON-schema output. It uses cached credentials after initial interactive authentication; docs explicitly describe capturing agent output in a program and CI automation. | A process adapter is technically feasible. These docs do not resolve whether a non-Google consumer application may use it as an inference provider under the individual terms. [Headless mode](https://antigravity.google/docs/cli/headless/) |
| Gemini Developer API | Gemini API keys belong to Cloud projects. Free/paid tiers and billing are managed separately through Cloud Billing/AI Studio. Paid pricing depends on token usage. | Suitable official application integration; budget and account setup must be presented separately from an Antigravity consumer subscription. [Billing](https://ai.google.dev/gemini-api/docs/billing/), [API keys](https://ai.google.dev/gemini-api/docs/api-key) |

## Terms constraint

Antigravity Additional Terms §6 explicitly classify third-party software, tools, or services accessing Antigravity as a breach, giving OpenClaw with Antigravity OAuth as an example. They warn of Antigravity and/or Gemini CLI suspension or termination. This is stronger evidence than merely failing to find a public endpoint. Directly reusing Antigravity consumer credentials from Lexnip falls within the described restriction (interpretation).

The opening paragraph exempts specified enterprise/Workspace access and Gemini Enterprise API-key access from these individual additional terms; the applicable enterprise terms then govern. Therefore this finding is not a blanket prohibition on Google's official APIs or SDK. [Antigravity Additional Terms](https://antigravity.google/terms)

## Supported application endpoint

Google documents native Gemini API access and an OpenAI-compatible REST route at `https://generativelanguage.googleapis.com/v1beta/openai/chat/completions`, authenticated with a Gemini API key. Compatibility covers Chat Completions; it should not be assumed to make Lexnip's existing ChatGPT Responses request/authentication a drop-in replacement. [OpenAI compatibility](https://ai.google.dev/gemini-api/docs/openai)

## Repository implications

- [ADR 0001](../adr/0001-chatgpt-plan-for-v1.md) specifies the existing ChatGPT subscription and ChatGPT as the sole V1 definition provider. Adding a second provider reopens its V1 scope; separately billed Gemini API access also changes the subscription preference recorded there.
- The app already has `IDefinitionProvider` and `ITranslationProvider` seams. Authentication/settings and result models still depend on `Lexnip.Connection` and ChatGPT; provider selection needs deliberate changes rather than only substituting a URL.
- Before implementation, select subscription-only versus separately billed API requirements. For the official API route, verify definition quality, Vietnamese translation, schema validation, latency, quota failures, cancellation, and credential storage with actual account access. For consumer CLI integration, first obtain explicit Google clarification covering Lexnip's intended usage.
