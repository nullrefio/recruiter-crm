# Documentation

| What | Where | For whom |
|---|---|---|
| `index.html` | A scrolling feature tour. Open it in a browser; it follows the system light or dark setting and prints cleanly | Directors, recruiters, anyone asking "what is this" |
| `tech-docs/` | Markdown for engineers: [`running-locally`](tech-docs/running-locally.md), [`architecture`](tech-docs/architecture.md), [`api`](tech-docs/api.md), [`ecosystem`](tech-docs/ecosystem.md), [`compliance`](tech-docs/compliance.md), [`messaging`](tech-docs/messaging.md), [`sources`](tech-docs/sources.md), [`phase4-extras`](tech-docs/phase4-extras.md) | Developers |

## Rules for editing

- **`index.html` stays feature and value language.** No stack, tests or deployment internals (standards section 27). It has no screenshots: nothing was photographed, because the product has not been run against its API.
- **The ecosystem story exists in three places and must match:** the website's `src/Nullref.RecruiterCrm.Website/src/pages/howItWorksContent.ts` (change this first), the "Where it fits" and "Honest status" sections of `index.html`, and `tech-docs/ecosystem.md`. Status words are "Built, not yet run live" and "Planned, optional"; never upgrade one without a real run or a real build.
- Its colours are the product's own tokens (`Website/src/index.css`), copied by value.
- Fix stale statements in place; the `AGENTS.md` files are the source of truth for code detail.
