# AI Studio Architecture — Claude Code Game Studios in Bharat Bus Simulator

**Adopted:** 2026-12-14. **Framework:** [Claude Code Game Studios](https://github.com/Donchitos/Claude-Code-Game-Studios)
**v1.3.0**, commit `abc0de79d6ce` (2026-11-09), MIT licence (copy: `.claude/LICENSE-claude-code-game-studios.txt`).
**Mode:** existing-project adoption. No `/start`, no `/prototype`, no template copied over the game.

## 1. What was integrated

| From the framework | Where | Notes |
|---|---|---|
| `.claude/agents/` (49) | same | unmodified; upgrades replace them |
| `.claude/skills/` (78), `rules/`, `hooks/`, `scripts/`, `docs/`, `engines/`, `genres/`, `settings.json`, `statusline.sh` | same | unmodified |
| `docs/engine-reference/unity/` | `Docs/engine-reference/unity/` | `VERSION.md` records the installed editor 6000.0.85f2 (docs describe 6.3 LTS) |
| `docs/CLAUDE.md`, `COLLABORATIVE-DESIGN-PRINCIPLE.md`, `WORKFLOW-GUIDE.md`, `skill-flow-diagrams.md`, `architecture/tr-registry.yaml`, `registry/architecture.yaml` | `Docs/` | `docs/` → `Docs/`: this Mac's APFS is case-insensitive, so framework paths resolve |
| `design/CLAUDE.md`, `design/registry/entities.yaml`, `production/session-state/` | same | skeleton only |
| `.gitattributes`, `.worktreeinclude` | root | LF rules for hooks; worktree local-config list |

**Not copied:** the template `CLAUDE.md` and `project.yaml` (project versions written instead), `src/` (Unity's code
root is `Assets/`), the framework's own `.github/` CI and `studio-tests/`, and the Godot, Unreal and Web references.

**Project-owned additions:**
- `CLAUDE.md`: project rules, real paths, the version gap.
- `project.yaml`
- `.claude/agents/environment-artist.md`
- `Tools/Tests/run_all.sh`, `Tools/Tests/RouteDrive.cs`
- `Tools/Audit/GraphicsAudit.cs`, `Tools/Audit/GraphicsBaseline.cs`
- `production/qa/evidence/`

## 2. Configuration (`project.yaml`)

| Key | Value | Why |
|---|---|---|
| `engine` | Unity 6000.0.85f2, C#, URP 17.0.4 Forward, PhysX | the installed editor, not the reference pin |
| `engine.code_root` / `test_root` | `Assets` / `Tools/Tests` | tests are Unity Pipeline `script run` suites, not NUnit under `Assets/Tests` |
| `modes.rigor` | `standard` → review lean, QA standard, docs balanced, stories balanced | a mature project: reviews and evidence without paperwork for every change |
| `team.size` | `small` (explicit override of rigor's `individual`) | brings technical-director, art-director and qa-lead into reviews |
| `modes.automation` | `guided`; always ask for scope, deletions, schema, architecture, version bumps, external calls | the user works in written briefs |
| `testing.strict.visual` / `ui` | `true` | graphics stories cannot close without screenshot evidence |
| `platform` | Mobile, touch, offline, no multiplayer | `/security-audit` skips network categories correctly |
| `performance` | 30 FPS / 33.3 ms, enforce `warn`; draw-call and memory ceilings **null until measured on a phone** | no invented budgets |
| `commands.test` / `build` / `smoke` | `bash Tools/Tests/run_all.sh [--build-android/--smoke]` | the framework's test command drives the real suites |
| `updates.check` | `false` | no GitHub release check from an offline project |

## 3. Studio roles and ownership

The seven leadership roles map onto existing agents. Only the Environment Artist is new: the shipped `world-builder`
covers lore and `level-designer` covers gameplay layout.

| Role (brief) | Agent | Owns (sole editor of production files) | Reviews |
|---|---|---|---|
| Technical Director | `technical-director` | architecture decisions (ADRs), `project.yaml` schema, generators' contracts, `AndroidBuilder` | all cross-system changes |
| Art Director | `art-director` | `Docs/GRAPHICS_ART_BIBLE.md`, visual acceptance of every graphics phase | captures in `production/qa/evidence/` |
| Graphics Technical Artist | `technical-artist` | materials, shaders, URP asset + renderer, post-processing, texture import rules, `MobileQuality` profiles | asset budgets |
| Environment Artist | `environment-artist` (project agent) | terrain layers, road surface and roadside dressing, vegetation set-up, building facades and props (through the generators) | data-honesty labels |
| Performance Analyst | `performance-analyst` | `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md`, baselines, profiling, device measurements | every graphics change's numbers |
| Unity Specialist | `unity-specialist` | C# runtime and editor code, scenes and prefabs, engine-API correctness against 6000.0 | code review |
| QA Lead | `qa-lead` | `Docs/GRAPHICS_QA_STRATEGY.md`, test suites, evidence rules, release gates | sign-off |

**Specialists used on demand:**
- `unity-shader-specialist`: Shader Graph and HLSL, terrain shader, foliage.
- `unity-addressables-specialist`: if asset streaming is adopted in Phase 8.
- `unity-dots-specialist`: only with a measured CPU need, e.g. ambient traffic; not for rendering.
- `tools-programmer` / `engine-programmer`: world generators.
- `qa-tester`: test cases.
- `security-engineer`: mods and save-data audits.

**Concurrency rule:** one agent edits a given production file at a time. Parallel work goes to separate files, or to
separate git worktrees (`isolation: worktree`) merged by the owner. Systems that need explicit sign-off before any
graphics task touches them:
- `BusController`, `BusCamera` (B3)
- `Navigation/*` (M8)
- `Mods/*` (B5)
- the world generators

## 4. Skills that apply to this project

| Need | Skill | Status here |
|---|---|---|
| Stage and gaps | `/project-stage-detect` | run 2026-12-14 → `production/project-stage-report.md` (Production, PASS) |
| Brownfield compliance | `/adopt` | run 2026-12-14 (infra) → `Docs/adoption-plan-2026-12-14.md` |
| Settings | `/project-settings` | use for any config change (it validates enums and writes the right file) |
| Visual identity | `/art-bible` | `Docs/GRAPHICS_ART_BIBLE.md` written in its spirit; run `/art-bible` to formalise into `design/art/art-bible.md` when asset stories start |
| Assets | `/asset-audit`, `/asset-spec` | the audit runs on Phase 2+ assets; specs per new asset set |
| Performance | `/perf-profile` | consumes `production/qa/evidence/*/baseline_editor.csv` and device captures |
| Architecture | `/architecture-decision`, `/architecture-review`, `/create-control-manifest` | next: Foundation ADRs (adoption plan step 2) |
| QA | `/qa-plan`, `/regression-suite`, `/smoke-check`, `/test-evidence-review`, `/soak-test` | `/smoke-check` = `run_all.sh --smoke`; `/soak-test` = the 15-min device session |
| Polish | `/team-polish` | per graphics phase: performance-analyst + technical-artist + qa-tester |
| Planning | `/create-epics`, `/create-stories`, `/estimate`, `/milestone-review` | the graphics phases become epics when Phase 2 starts |

**Not for this project:**
- `/start`, `/prototype`, `/brainstorm`, `/vertical-slice`: these create new games.
- `/team-combat`, `/team-live-ops`, `/team-narrative`: no matching systems.
- `/setup-engine`: config already written by hand from the real project. Its web lookups are unnecessary.
- `/test-setup`: its GitHub Actions + NUnit scaffold cannot drive Pipeline suites.

## 5. Hooks and safety (audited before installation)

Every hook was read before installing.

**What runs:**

| Event | Hook(s) | Behaviour |
|---|---|---|
| SessionStart | `session-start`, `detect-gaps` | print context |
| PreToolUse Bash | `validate-commit`, `validate-push` | advisory; they block commits that stage invalid data JSON |
| PreToolUse Write/Edit | `validate-registry`, `validate-write` | warnings only |
| PreToolUse Read | `validate-read` | refuses whole-file reads of design and architecture docs over 40 KB; read them by section |
| PostToolUse | `validate-assets`, `validate-skill-change` | JSON validity, naming warnings for lowercase `assets/` only |
| Other | `notify`, `pre-compact`, `session-stop`, agent logs | notifications and session logs |

**Network:** none, except `update-check.sh`, which fetches GitHub's latest-release once a day. It is **disabled** here
(`updates.check: false`).

**Permissions** (from `.claude/settings.json`):
- **Deny:** `rm -rf` (all spellings), `git push --force`, `git reset --hard`, `git clean -f`, `sudo`, `chmod 777`,
  reading or writing `.env*`.
- **Allow:** the framework's own read-only helper scripts.
- **Mode:** `defaultMode: default`, ask-first.

Unity-specific asset files (`.unity`, `.prefab`, `.asset`) are not hook-blocked.

**Status line:** `.claude/statusline.sh` shows stage and context use; it only reads local files.

## 6. Version control

- Local git, pushed to the **private** GitHub repo `ChaudharyVishal007/New_Project`.
- `main` holds the untouched pre-integration baseline (`de6079f`), merged with the repo's starter commit (`6b01210`).
- Integration work is on `ccgs-integration`; each graphics phase gets its own branch.
- Ignored: `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Backups/` (APKs and snapshots), `Reference/` (third-party
  photos), `*.apk`, local CCGS files.
- No force pushes or history rewrites (they are also deny-listed).

## 7. Known framework limits here

- The Unity engine row has no build or test commands; this project supplies them (`run_all.sh`).
- The engine reference describes 6.3 LTS, ahead of the installed 6.0. Agents must check that APIs exist in 6000.0.
- `artifact-check.sh` only sees framework paths: 25 of 49 lifecycle steps report `NO_CHECK`, and this project's
  milestone docs are invisible to it.
- Framework skills and agents load when Claude Code **starts** in the project root. They are available in sessions
  started there.
