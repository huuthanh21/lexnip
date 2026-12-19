# Use fresh Antigravity CLI sessions for Gemini

Lexnip uses the official Antigravity CLI for Gemini definitions, Vietnamese context translations, and model discovery. The CLI's signed-in catalog exposes Helium on the tested account. Lexnip's direct OAuth connection omitted Helium from its model list and returned HTTP 404 for both tested IDs. This supersedes [ADR 0003](0003-antigravity-oauth-provider.md).

Gemini defaults to Helium Low. Each request starts a new headless process in a dedicated Lexnip working folder and validates the terminal structured result. The custom agent requests no default components and lists only the schema's `finish` tool. Lexnip turns off automatic shell execution, supplies deny rules for shell, file, web and MCP access, and rejects unexpected tool events. It does not resume or share a conversation between lookups. The CLI controls its client environment and Google controls its server instructions. Lexnip does not verify that all inherited instructions are absent.

Antigravity manages its own sign-in and saves local conversations, including the text sent for lookup. Lexnip does not import CLI tokens. Disconnecting Gemini in Lexnip does not sign the user out of Antigravity or delete its history. ChatGPT remains independent.
