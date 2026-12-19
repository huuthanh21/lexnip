# Privacy

## What leaves your device

Lexnip captures the monitor when you start a lookup and recognizes text on your device. It does not upload the screenshot. For a word definition, Lexnip sends the word and the surrounding text group to the provider you chose. The group can include a full paragraph. **Translate context** sends the group again in a separate request. Both requests can include the source app's executable filename and window title. Lexnip does not send the full executable path.

The selected provider processes the request under its own terms and data settings. Gemini uses Google's Antigravity CLI and the account currently signed in to `agy`. Avoid using lookup over private text or in a window whose title contains information you do not want to send. Lexnip does not switch providers if a request fails.

When you sign in or refresh a connected account, Lexnip contacts that provider. It also refreshes model lists for connected accounts at startup. Lexnip can fetch public model metadata without sending your account credentials to GitHub.

## What stays on your device

Lexnip does not save screenshots or maintain a lookup history of its own. For Gemini, `agy` saves each lookup as a separate conversation under `%USERPROFILE%\.gemini\antigravity-cli\conversations`. This history can contain captured text, source application metadata, and the reply. Use `agy conversations` to list or delete it. Lexnip keeps ChatGPT grants under `%USERPROFILE%\.lexnip\connection`, protected by Windows DPAPI and permissions limited to your Windows user. Lexnip Dev uses a separate `.lexnip-dev` profile, but both channels use the same Antigravity CLI sign-in and history.

The profile also contains settings, cached model lists, and diagnostic logs. Normal logs record timings, counts, model names, and error categories, not screenshots, captured text, provider replies, or credentials. Explicit diagnostic modes can write reports containing fixture text or screenshots. Review any report before sharing it.

Uninstalling Lexnip preserves its profile. Signing out of ChatGPT in Lexnip clears its usable local tokens. Disconnecting Gemini stops Lexnip from using the Antigravity CLI. It does not sign out of Antigravity or remove its conversations. To revoke access at the provider, use the provider's account settings. To remove local settings, logs, and saved account data too, quit Lexnip and delete the `.lexnip` profile folder. This does not delete data already received by a provider.
