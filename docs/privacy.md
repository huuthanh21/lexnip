# Privacy

## What leaves your device

Lexnip captures the monitor when you start a lookup and recognizes text on your device. It does not upload the screenshot. For a word definition, Lexnip sends the word and the surrounding text group to the provider you chose. The group can include a full paragraph. **Translate context** sends the group again in a separate request. Both requests can include the source app's executable filename and window title. Lexnip does not send the full executable path.

The selected provider processes the request under its own terms and data settings. Gemini uses an unofficial Antigravity integration. Avoid using lookup over private text or in a window whose title contains information you do not want to send. Lexnip does not switch providers if a request fails.

When you sign in or refresh a connected account, Lexnip contacts that provider. It also refreshes model lists for connected accounts at startup. Lexnip can fetch public model metadata without sending your account credentials to GitHub.

## What stays on your device

Lexnip stores no lookup history or screenshots during normal use. It keeps account grants under `%USERPROFILE%\.lexnip\connection`, protected by Windows DPAPI and permissions limited to your Windows user. Lexnip Dev uses a separate `.lexnip-dev` profile.

The profile also contains settings, cached model lists, and diagnostic logs. Normal logs record timings, counts, model names, and error categories, not screenshots, captured text, provider replies, or credentials. Explicit diagnostic modes can write reports containing fixture text or screenshots. Review any report before sharing it.

Uninstalling Lexnip preserves its profile. Signing out in Lexnip clears usable local tokens. To revoke access at the provider, use the provider's account settings. To remove local settings, logs, and saved account data too, quit Lexnip and delete the `.lexnip` profile folder. This does not delete data already received by a provider.
