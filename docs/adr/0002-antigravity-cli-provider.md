# Use the official Antigravity CLI for Gemini requests

Superseded by [ADR 0003](0003-antigravity-oauth-provider.md) on October 13, 2026. The user rejected the CLI's uncontrolled agent system prompt and chose a direct OAuth provider instead.

On October 13, 2026, the user chose Gemini for both contextual definitions and Vietnamese translation after comparing latency and output quality. This supersedes ADR 0001's ChatGPT-only provider scope for subsequent development: default to account-authenticated `agy` headless mode with Gemini 3.8 Flash Low / low, and retain ChatGPT as a selectable alternative. Separately billed API keys are outside the user's requirement; Lexnip delegates authentication to the official CLI and does not extract or reuse its credentials.

Keep a serialized CLI session warm because fresh-process startup missed the latency target in the historical CLI benchmarks. Each turn declares an independent source and task; rotate after 20 completed turns, and discard the process on cancellation, invalid output or failure. The CLI retains conversation context within that session, so this is not stateless inference; cancellation or rotation incurs startup delay. Official CLI storage and Google account terms remain external constraints, including unresolved consumer integration permission.
