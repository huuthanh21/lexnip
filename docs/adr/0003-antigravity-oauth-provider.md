# Send Gemini requests directly through Google OAuth

Superseded by [ADR 0004](0004-antigravity-headless-provider.md).

On October 13, 2026, the user reopened [ADR 0002](0002-antigravity-cli-provider.md): a CLI coding agent has system instructions Lexnip cannot replace. Adapt the direct request and OAuth approach from [pi-antigravity](https://github.com/Rahularya01/pi-antigravity), defaulting to Gemini Flash Low for both definitions and Vietnamese translation, with ChatGPT selectable.

Each request sends Lexnip's systemInstruction and the current source only, with fresh request/session identifiers, no tools and no agent loop. Reuse HTTP connections, not conversation history. Stream provisional meanings, require a successful terminal finish reason, and validate completed definitions with the existing eight-field parser. The internal endpoint's native response-schema support is unverified, so JSON is prompted and validated locally. This removes the client coding prompt; it makes no claim about hidden server instructions.

Google consent uses Authorization Code with PKCE, independent state, loopback callback and renewable access. Lexnip obtains its own credentials and protects them with DPAPI and owner-only ACLs in separate dev/release profiles; it does not import CLI tokens. Reconnect failures preserve the previous connection; sign-out prevents late consent from restoring it. The bundled OAuth registration and protocol compatibility header mirror Pi's use of Google's desktop client. This is an unofficial internal API integration with eligibility and support uncertainty, not a Lexnip-owned registration or a published Google provider contract. See the [upstream implementation](https://github.com/Rahularya01/pi-antigravity).

The user's Settings revision on October 13 removes the protocol/model explanation from the UI. A single Accounts card exposes independent Gemini and ChatGPT sign-ins. Both accounts can remain connected at once; the provider selector saves immediately and only changes routing, without signing either account out or cancelling its consent flow.

Prior CLI latency and quality results do not validate the direct provider. Synthetic checks establish request, streaming, storage and cancellation behavior; live sign-in and benchmarking are required before claiming the three-second latency target or production readiness.
