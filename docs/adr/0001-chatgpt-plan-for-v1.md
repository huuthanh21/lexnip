# Use the ChatGPT plan for v1 AI requests

Lexnip v1 will pursue official Sign in with ChatGPT and plan-authorized Responses requests using the user's existing Plus subscription, rather than requiring a separately billed API key. This fits the personal, locally running app and the user's preference to use an existing subscription; ChatGPT is the sole v1 definition provider, so provider outages and usage limits prevent AI results. Verify actual account permission, available models, quality, and latency in a feasibility check before committing the full implementation to this route; a paid or remotely hosted product would require revisiting this decision.

Reference: [Official desktop integration guide](https://developers.openai.com/cookbook/articles/sign-in-with-chatgpt).
