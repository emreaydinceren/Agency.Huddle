# Type-checking the browser scripts

The scripts under `src/Huddle.App/wwwroot/` stay plain JavaScript with no build step. A file opts in to type
checking with `// @ts-check` on its first line and JSDoc types (`/** @param {HTMLTextAreaElement} el */`). This
folder runs TypeScript's checker over those files and emits nothing.

```powershell
pwsh -NoProfile -File tools/typecheck/check.ps1
```

`check.ps1` runs `npm ci` against the committed `package-lock.json` and then `tsc --noEmit -p .`. TypeScript is
pinned to 7.0.2 in `package.json`. It needs only `node` on PATH: the CI image's Node has no npm, so the script gets npm
through `corepack` when it's missing.

It runs as the `TypeCheck=` step of `agents/scripts/Check-All.ps1`. In CI, it's the "Type-check browser scripts" step
of the `validate` job in `.gitea/workflows/ci-shared.yaml`, before restore, so a type error fails in seconds.

## What is checked

`tsconfig.json` lists the files under `files`. `checkJs` is off, so only files that start with `// @ts-check` report
errors. Modules they import are still read for types, so the vendored `lib/noble` code, which has no annotations, adds
no noise. `strict` is on.

The pilot files are `composer.js` and `auth.js`. To add a file:

1. Put `// @ts-check` on its first line.
2. Add its path to `files` in `tsconfig.json`.
3. Annotate it until `check.ps1` exits 0.

An absolute import such as `/auth-core.js` needs an entry in `paths`.

Editors (VS, VS Code) also honour `// @ts-check`, so a file that opts in shows type errors as you edit it.
