## Project context

Lexnip is a Windows tray app for language learners: local OCR identifies English
words and phrases on screen, Gemini or ChatGPT explains them in context, and
word and context translations into the chosen translation language (Vietnamese
by default) are available on request. The C#/.NET app combines a WinUI shell
with native Win32 overlays and input handling.

## Routing

- **Build, run, or verify:** start with root `README.md` for supported commands
  and setup. `Build.ps1`, `Run.ps1`, and `scripts/` own tooling and packaging;
  `dist/` is generated output.
- **App behavior or UI:** read `src/Lexnip.App/README.md` for behavior boundaries
  and diagnostics, then work in `src/Lexnip.App/`. Its `Platform/` directory owns
  native interop, capture, and OCR; `Identity/` owns the Windows OCR identity.
- **Provider connections:** work in `src/Lexnip.Connection/` for Gemini and
  ChatGPT authentication, secure account storage, provider requests, and
  response validation.
- **Regression checks:** app checks and native diagnostic modes live alongside
  the app source; isolated connection checks live in
  `tests/Lexnip.Connection.Checks/`. Use the READMEs to select relevant checks.

## Local verification

After finishing app changes, run `Run.ps1` to build and launch the dev app so
the user can verify right away. For the release build, ask whether the user
wants it installed and run `Install.ps1` yourself on confirmation rather than
asking them to run install commands.

## Documentation hygiene

After behavior, UX, or architecture changes, update `AGENTS.md`, `PRODUCT.md`,
`README.md`, `GLOSSARY.md`, and `src/Lexnip.App/README.md` as needed so they
stay in sync with the shipped app.

## Agent skills

### Issue tracker

Issues and specs live as local Markdown files under `.scratch/`.
Read `docs/agents/issue-tracker.md` when creating, fetching, or updating tickets.

### Triage labels

Use the five canonical triage roles.
Read `docs/agents/triage-labels.md` when assigning triage status.

### Domain docs

Use a single-context layout: root `GLOSSARY.md` and `docs/adr/`.
Read `docs/agents/domain.md` before exploring the codebase.
