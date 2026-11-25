# Agency.Huddle

The product is **Agency.Huddle**. Two identifiers still carry the old code name
`Team` and must not be renamed to match the brand: the `mcp__team__` tool prefix
(model-facing prompt text across `src/Huddle.App` and every persona; a test pins it;
no brand benefit) and the `Team:` config root (a breaking change for any running
install). Everything else carries the brand: namespaces are `Agency.Huddle.*`, so
the project `Huddle.App` declares `Agency.Huddle.App`, and the one solution is
`Huddle.slnx` at the repo root.

## Orientation

Start at `docs/Index.md`. It routes you by task and by feature to the one page that
owns the answer, so you read the row you need rather than every file or a guess from
a title. `docs/Huddle.EngineeringGuide.md` is the source of truth for the chat
surface: the idea, every `Team:` configuration key and the build. Two pages are
binding — `docs/engineering/rules.md` before editing `src/Huddle.App`, and
`docs/engineering/traps.md` before touching `Huddle.Acp`, `Huddle.Contracts` or the
wire protocol.

To find your way in `src/`, search `docs/engineering/code-map.md` before exploring, and
again when you move to a new area.

When you add, rename or delete a page under `docs/`, change `docs/Index.md` in the
same commit. `agents/scripts/Check-DocIndex.ps1` (run by `Check-All.ps1`) fails
otherwise.

Do not orient from `README.md`: it is the product's front door for visitors, a shared
root file, and it routes to `docs/Index.md` rather than repeating it. A change to what
the product does, how it installs or how it builds may need a line there too.

## Two projects, one build root

Both efforts build from the single solution `Huddle.slnx` at the repo root.
Beyond that they are independently owned; neither side edits the other's
subtree, and root files are shared — announce changes before making them.

| | ACP effort | Chat surface |
| --- | --- | --- |
| Source | `src/Huddle.Acp`, `src/Huddle.Console` | `src/Huddle.App`, `src/Huddle.Contracts`, `src/Huddle.MockAdapter`, `src/Huddle.SkillPacks`, `src/Huddle.Packs`, `src/Huddle.Analyzers` |
| Tests | `tests/Huddle.Acp.Tests` | `tests/Huddle.Tests.*`, `tests/Huddle.Analyzers.Tests` |
| Docs | `docs/engineering/acp-*.md` | `docs/Huddle.EngineeringGuide.md`, `docs/engineering/**` (except `acp-*.md`), `docs/adr/**`, `docs/Huddle.Adapters-*.md`, `docs/Huddle.SkillPacks*.md` |

`src/Huddle.MockAdapter` (assembly `mock-acp`) is the one place the two subtrees touch by
design: it **links** `FakeAcpAgent.cs`, `PromptContext.cs` and `FakeRpcError.cs` out of
`tests/Huddle.Acp.Tests/Fakes/` with `<Compile Include=… Link=…>` rather than copying them, so
there stays one implementation of what an ACP agent does and it is the ACP effort's. **Editing
any of those three files changes two assemblies** — verify `Huddle.Acp.Tests` *and*
the `MockAdapter/` folders of `tests/Huddle.Tests.Agents` and `tests/Huddle.Tests.Personas` before concluding.

## C# code

Whenever you write or edit a C# file in this repo (`.cs`, `.csx`, `.razor`, `.cshtml`),
follow `agents/CSharpPrinciples.md`. It is not advisory — it defines the house style for
this solution, and a `PreToolUse` hook in `.claude/settings.json` re-states it on every
C# write or edit.

Warnings are errors and nullable is on (`Directory.Build.props`). Package versions
live only in `Directory.Packages.props` — a `Version` on a `PackageReference` is an
error. The solution has tests, and the trailing `--` is required or the run
reports "Zero tests ran" and reads as a no-op:

```powershell
dotnet build Huddle.slnx
dotnet test  Huddle.slnx --
```

## Running the app

When an agent starts `run.ps1`, it always passes `-NoBrowser`. Without it the script opens a tab in
the owner's own browser as soon as the app listens, a background run included. `-DryRun` needs no
flag: it starts nothing. The `preview_start` configurations in `.claude/launch.json` already pass it.

## CI

Gitea Actions validates every PR into `main` and every push to `main`: restore,
build and test `Huddle.slnx` (trailing `--` included), plus a gitleaks secret scan
and a vulnerable-dependency check. The workflows are `.gitea/workflows/ci-pr-local.yaml`
and `ci-main-local.yaml`, run by a runner on the Windows desktop (label `dotnet-10-local`, see
`agents/CIPipeline.md`); both call the one `validate` definition in `ci-shared.yaml`, so a
change to the gate is made there, once. It also runs the doc-index check (a `docs` job, on
every PR and push, docs-only ones included). `.gitea/**` and `.gitleaks.toml` are shared root-level files —
announce changes the same way as any other.

Do **not** run the Linux Docker repro as a routine check, and do not add it to a delivery
plan's verification steps: a run rebuilds the whole solution from a clean copy, takes 4-20
minutes and a lot of tokens, and CI already runs the same restore, build and test on Linux at
check-in. Verify on Windows (build, tests, the `Check-*` scripts) and let CI catch a
Linux-only failure. Run the repro only to debug a red CI run, and only when the CI log is not
enough.

Most red runs are avoidable without the repro. They fall into four recurring groups: tests that
assume timing under load, product races that only load exposes, paths that assume Windows (`\`,
case-insensitivity), and fixtures outside `.gitleaks.toml`'s path allowlist. Before pushing a test,
read the flaky-test table and [Passing on Linux CI](agents/Testing.md#passing-on-linux-ci) in
`agents/Testing.md`. When you fix a root cause, grep for the same shape and fix every instance in
the same PR, because the siblings go red one after another otherwise.

Read `agents/CIPipeline.md` before debugging a red run. It carries the local Docker
repro and the environmental failure modes, including the two that look like code
regressions and are not: a stale SDK image against `global.json`'s `latestPatch` pin,
and the six tests that need `node` on PATH.

Read `agents/GiteaOperations.md` before talking to the remote directly — opening a PR,
listing or deleting a branch, or re-running a workflow via the Gitea API rather than the
web UI. `origin` is a self-hosted Gitea instance, not GitHub, so `gh` does not work here.

## Agent guides

Read the one that matches the stage you're in:

| Guide | Read it when |
| --- | --- |
| `docs/engineering/UXDesignGuidelines.md` | Building, changing or reviewing anything a Human sees: what to use for each need, the catalog of reusable components and helpers, which document owns which rule, and the duty to name containers by and update `wireframes.md`. Read it before exploring the UI code |
| `agents/MudBlazorDesign.md` | Writing a spec or plan with UI: does MudBlazor already ship it, and where is the example |
| `agents/MudBlazorImplementation.md` | Coding or testing a component: the house pattern to copy, the rules MudBlazor examples break, the API facts already checked |
| `agents/Testing.md` | Writing or changing any test: what a test must pin, proving it can fail, flaky-test triage, the shared helpers, prompts and goldens |
| `agents/BlazorTesting.md` | Testing a Razor component with bUnit, and the Razor traps those tests catch |
| `agents/DeliveryPlaybook.md` | Running a project plan with parallel subagents; its scripts are in `agents/scripts/` |
| `agents/GiteaToGitHubPlaybook.md` | Touching `sync-github.yaml`, `.github/workflows/ci.yaml` or `.gitleaks.toml`, or taking a GitHub pull request: the scrubbed public mirror, its rules and the merge flow |

@agents/CSharpPrinciples.md
