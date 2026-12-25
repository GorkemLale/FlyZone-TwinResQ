# FlyZone Drone Builder (web)

Browser app from docs/PROJECT_BRIEF.md §2a: pick drone parts, and a deterministic rules engine checks compatibility live; an advisory AI assistant explains the findings.

```bash
npm ci
npm run dev        # http://localhost:5173
npm test           # Vitest
npm run typecheck  # tsc -b
npm run lint       # oxlint
npm run build      # dist/
```

- `netlify/functions/`: the server functions: the assistant, and for a class the sign-in (`join.ts`), the survey (`survey.ts`) and the panel's report (`class.ts`). `worker/` runs the same ones on Cloudflare, with the AI model of the same account and no key (`../wrangler.jsonc`, docs/SETUP.md).
- `src/domain/`: catalog types (`types.ts`) and loader, and what counts as a learner's name and number (`learner.ts`, also for the server). The data lives in `../data/parts/catalog.json`, validated by `../data/parts/catalog.schema.json`.
- `src/join/`: the registration page for learners at `/kayit`. It posts to the same `join.ts` as the game's sign-in.
- `src/panel/`: the class panel at `/panel`: who has registered, who plays, who asks how much, and the survey. Its questions come from `../data/survey/questions.json`, which the game's tests write.
- `src/rules/`: compatibility rules engine (pure functions, see AGENTS.md §4b).
- `src/i18n/`: Turkish (default), English and Arabic UI. The English text is the key: add any new UI text to `tr.ts` and `ar.ts`, or it will not type-check. Arabic runs from right to left: use logical CSS (`margin-inline-start`, `text-align: start`), and wrap product names in `<bdi>` and values with a unit in `i18n.isolate`. Rules findings carry an English `template` and `args`, which the UI translates; `message` stays English for the shared fixtures and the Unity engine.
- `src/test/fixtures.ts`: made-up parts for tests only (`fixture-*`, example.com sources).
