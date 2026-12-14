# Bharat Bus Simulator — Claude Code Game Studios

An existing, advanced **Unity 6** bus simulator on the real Kangra / Dharamshala road network,
developed with the Claude Code Game Studios framework (1.3.0, adopted 2026-12-14; see
`Docs/AI_STUDIO_ARCHITECTURE.md`). **This is not a template and not a new game.**

**Studio goal:** a high-quality Indian mountain-road bus simulator with realistic graphics,
believable environmental detail and **stable Android performance**. Graphics realism and Android
performance are the primary engineering priorities.

## Technology Stack

- **Engine**: Unity 6000.0.85f2, URP 17.0.4 (Forward), PhysX 3D WheelCollider vehicle
- **Language**: C#
- **Platform**: Android ARM64, API 26+, Vulkan with GLES3 fallback, landscape, **fully offline**
- **Version Control**: Git (local), milestone branches. Baseline commit `de6079f`
- **Build System**: `Assets/BharatBus/Editor/AndroidBuilder.cs` (IL2CPP), driven through the Unity Pipeline CLI
- **Asset Pipeline**: Blender 5 generator scripts in `Tools/Blender/` → `Assets/BharatBus/Art/`;
  world generation from OSM, Copernicus GLO-30 and Microsoft building footprints (`MapData/`, `Assets/BharatBus/Editor/`)
- **Editor control**: the Unity Pipeline package (`~/.unity/bin/unity command …`) drives the OPEN editor:
  `script run|eval`, `script recompile`, `editor.playmode start|stop`, `capture game_view`, `console status`

## Engine Version Reference

@Docs/engine-reference/unity/VERSION.md

> **Version gap:** the reference docs describe **Unity 6.3 LTS**; this project runs **6000.0.85f2**.
> APIs added in 6.1–6.3 (for example Mesh LOD, Shader Build Settings) **do not exist here**. Check that an
> API exists in 6000.0 before using it, and say "unverified" when unsure.

## Project Structure

@.claude/docs/directory-structure.md

**Project-specific paths (they override the generic tree above):**
- Code: `Assets/BharatBus/Scripts/` (runtime), `Assets/BharatBus/Editor/` (editor tools)
- Generated world: `Assets/BharatBus/Generated/` (terrain, roads, buildings, vegetation; built from `MapData/`)
- Scene: `Assets/Scenes/HP_Kangra.unity` — the only build scene
- Tests: `Tools/Tests/*.cs` (Pipeline `script run` suites; `bash Tools/Tests/run_all.sh`)
- Docs: `Docs/` (capital D; the framework's `docs/` paths resolve here on this case-insensitive Mac)
- Visual QA evidence: `production/qa/evidence/<milestone>/` (real Unity captures only)
- Private, never committed or shipped: `Reference/` (third-party photos and renders), `Backups/`

## Project Rules (non-negotiable; they extend the framework rules)

1. **Offline.** No INTERNET permission, no online services, accounts, servers, telemetry or cloud
   dependencies. Every APK build must be checked with `aapt dump permissions`.
2. **Preserve working systems.** Never rebuild from scratch, replace the Kangra scene, the terrain system,
   bus physics (B3), offline navigation (M8) or the vehicle-mod loader (B5) without a demonstrated, approved need.
   Inspect the existing implementation before proposing an alternative.
3. **Real geography.** Never invent roads, stops, stations, bridges, tunnels or landmarks: placement comes from
   OSM/DEM data. Label content `REAL_DATA`, `DERIVED` or `APPROXIMATION`, and never present an approximation as real.
4. **Licences.** Only CC0, procedural or project-owned textures and models. Reference photos are for study only.
   No proprietary logos, liveries or official seals. Third-party mod packages (e.g. BUSSID) are never imported or copied.
5. **Measure, don't claim.** Editor numbers are not Android numbers. Never claim physical-device results,
   photorealism, official status or a performance gain that was not measured.
6. **Graphics changes need evidence:** a before/after capture from the same camera, console errors 0, the relevant
   test suites, and a performance measurement (`Docs/GRAPHICS_QA_STRATEGY.md`). A visual gain that breaks
   the budget in `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md` is rejected.
7. **Backups and branches.** Commit before risky work; one branch per milestone; no force pushes, no history rewrites.
8. **Reports** use real numbers and state plainly which tests ran in the Editor and which ran on a phone.

## Studio Roles and File Ownership

See `Docs/AI_STUDIO_ARCHITECTURE.md` for the role map: technical-director, art-director, technical-artist,
environment-artist, performance-analyst, unity-specialist and qa-lead, plus the specialists.
**One owner edits a production file at a time.** Agents working in parallel use separate files or worktrees.

## Technical Preferences

`project.yaml` at the repo root is the primary config store — engine, specialists,
naming, platform, performance, modes. Skills resolve it via `resolve_config`
(see `.claude/docs/config-resolution.md`).

`.claude/docs/technical-preferences.md` is the **legacy fallback**, read on demand
when a key is absent from `project.yaml`.

## Coordination Rules

@.claude/docs/coordination-rules.md

## Collaboration Protocol

**User-driven collaboration, not autonomous execution.**
Every task follows: **Question -> Options -> Decision -> Draft -> Approval**

- Agents MUST ask "May I write this to [filepath]?" before using Write/Edit tools
  (exempt: `active.md` appends, agent memory, a subagent's new file at the path
  its orchestrating skill named; see `.claude/rules/agent-memory.md`).
  **Project note:** the user works through detailed written briefs. A brief that names the work and its files is
  the approval for those files (`modes.automation: guided`). Anything outside the brief still needs a question.
- Agents MUST show drafts or summaries before requesting approval
- Multi-file changes require explicit approval for the full changeset
- No commits without user instruction (the user has asked for commits at meaningful milestones)
- A skipped or dismissed question is not an answer: act on nothing, re-ask in
  plain text and wait
- Started outside this file's folder? Warn first: hooks, deny rules and the
  ask-first mode load only when Claude Code starts here

**Never run `/prototype` or `/start` in this project**: they create new games. Use `/project-stage-detect`, `/adopt`,
`/asset-audit`, `/perf-profile`, `/architecture-review`, `/qa-plan`, `/regression-suite`, `/team-polish`.

See `Docs/COLLABORATIVE-DESIGN-PRINCIPLE.md` for full protocol and examples.

## Coding Standards

@.claude/docs/coding-standards.md

## Context Management

Read `.claude/docs/context-management.md` on demand — it is a reference, not
session context. Two of its conventions are load-bearing and cited by name
elsewhere in the repo, so they are restated here rather than lost:

- **`production/session-state/active.md` is the session checkpoint.** The file is
  the memory, not the conversation. Read it first after any compaction, crash, or
  `/clear`.
- **Helpers in `.claude/scripts/` emit observations, never verdicts.** A script
  that scores or judges will eventually contradict a mode or override it cannot
  see. (Cited by `artifact-check.sh` and `adr-dep-graph.sh`.)
