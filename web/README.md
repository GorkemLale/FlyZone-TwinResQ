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

- `src/domain/`: catalog types (`types.ts`) and loader. The data lives in `../data/parts/catalog.json`, validated by `../data/parts/catalog.schema.json`.
- `src/rules/`: compatibility rules engine (pure functions, see AGENTS.md §4b).
- `src/i18n/`: Turkish (default) and English UI. The English text is the key: add any new UI text to `tr.ts` with its Turkish, or it will not type-check. Rules findings carry an English `template` and `args`, which the UI translates; `message` stays English for the shared fixtures and the Unity engine.
- `src/test/fixtures.ts`: made-up parts for tests only (`fixture-*`, example.com sources).
