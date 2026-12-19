# Teaching notes

- Workspace lives in `sense4pc/learn/` so it stays separate from the project's `CONTEXT.md` and ADRs. Lessons use the project's CONTEXT.md terms (Effect, Game Event, Profile).
- Learner already has `prototypes/trigger-arbitration/trigger_probe.py`. Anchor lessons to the bytes it sends.
- MISSION.md is a draft inferred from the repo. Confirm with the learner at the next session.
- No GLOSSARY.md yet: add terms (valid flag, common block, trigger block, mode byte) only after the learner shows they can use them.
- Open finding from lesson 0001 research: the probe's "off" effect is mode `0x00`. dualsensectl and Nielk1 both use `0x05` for Off. Probe mode `0x01` is the unofficial Simple_Feedback mode. Worth checking on hardware during the ADR 0005 spike.
- Shared components: `assets/course.css`, `assets/quiz.js`, `assets/report-map.js` (byte/field data), `assets/hex-grid.js` (annotated / editable byte grid with checker).
