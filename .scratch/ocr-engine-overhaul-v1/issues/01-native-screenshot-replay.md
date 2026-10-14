# 01: Replay native screenshots through the existing lookup pipeline

Status: claimed
Type: task
Blocked by: None (can start immediately)
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** a saved screenshot can produce recognized words, clickable lookup targets, selected-occurrence offsets, and context through the same screenshot-to-snapshot boundary used for live capture. Existing Windows OCR supplies the baseline while the app's behavior remains intact.

## Acceptance criteria

- [ ] Separate native monitor pixel capture from engine-specific image preparation using the smallest necessary prefactor; preserve own-window exclusion, frozen native screenshot pixels, capture serialization, and the existing controller-facing capture contract.
- [ ] Extend explicit replay to report the complete snapshot behavior, including word bounds, lookup targets, paragraph/context output and requested click-point selections. Live and replay use the same recognition operation for a given engine and native source pixels.
- [ ] Assemble and annotate an initial 2K corpus of ordinary successes and available reported failures. Record exact dimensions from each image rather than hard-coding the meaning of 2K. Identify coverage gaps without claiming the missing real-game evidence already exists.
- [ ] Freeze expected target text, click points and text-group/context expectations before tuning. Retain separate evidence for missed words, wrong words, wrong selection and wrong context.
- [ ] Baseline replay is explicit and opt-in; ordinary diagnostics do not persist captured screenshots or source text. Preserve existing OCR/controller and activation checks while making the prefactor.

Why first: the shared boundary and fixtures make each subsequent replacement slice measurable without repeatedly launching a game, and keep the necessary prefactor independently verifiable.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

