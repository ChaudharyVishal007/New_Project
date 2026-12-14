# Adoption Plan

> **Generated**: 2026-12-14 by `/adopt infra`
> **Project phase**: Production (`project.yaml`; observed stage agrees: `production/project-stage-report.md`)
> **Engine**: Unity 6000.0.85f2 (reference docs pinned to 6.3 LTS; gap recorded in `Docs/engine-reference/unity/VERSION.md`)
> **Template version**: v1.3.0
> **Tier**: `workflow: standard`

Scope of this run: infrastructure (2e), project config (2f) and v1.0 migration (2g) only. No GDD, ADR or story
format audit ran, because none exist in framework format yet. Re-run `/adopt` (full) once ADRs exist.

## Audit results

| Check | Result |
|---|---|
| v1.0 migration (2g) | Not needed: `migrate-v1-config.sh --dry-run` → "Nothing to do: project.yaml exists and no legacy config was found." |
| Stage (`project.stage`) | Present: Production |
| Engine reference `Docs/engine-reference/unity/VERSION.md` | Present; **installed version recorded as 6000.0.85f2 (docs describe 6.3)** |
| Engine config (`engine.name/version/language/rendering/physics`) | Configured |
| Naming (`naming.*`) | Configured (PascalCase/camelCase, Unity conventions) |
| Performance (`performance.*`) | Partly: 30 FPS / 33.3 ms set; `draw_call_limit` and `memory_ceiling_mb` deliberately null until a physical-device baseline exists — **MEDIUM** |
| TR registry `Docs/architecture/tr-registry.yaml` | Present (empty template; filled by `/architecture-review`) |
| Control manifest | Absent — **HIGH** by the template's rating, but it is generated from accepted ADRs and there are none yet; it follows step 2 |
| Sprint status `production/sprint-status.yaml` | Absent — MEDIUM in the template; **not applicable**: this project runs milestone briefs, not sprints |
| Traceability matrix | Absent — MEDIUM; created by `/architecture-review` |

No BLOCKING gaps.

## Step 1: Fix Blocking Gaps

None.

## Step 2: Fix High-Priority Gaps

### 2a. Foundation ADRs, then the control manifest
**Problem:** architecture decisions live in milestone prose. Without ADRs, `/create-control-manifest`,
`/architecture-review` and the stories' ADR checks have nothing to read.
**Fix:** `/architecture-decision` for: offline-only runtime; URP Forward single asset + MobileQuality runtime profiles;
generated world from MapData (OSM/DEM/footprints); instanced ForestRenderer; mesh-memory policy (Read/Write, collision
meshes); vehicle mods as data-only `.vehiclemod`. Then `/create-control-manifest`.
**Time:** 1–2 sessions.
- [ ] 5–6 Foundation ADRs accepted
- [ ] `Docs/architecture/control-manifest.md` created

## Step 3: Bootstrap Infrastructure

### 3a. Register requirements
Run `/architecture-review` after step 2 (creates the traceability matrix, fills `tr-registry.yaml`).
- [ ] traceability matrix created

### 3b. Sprint tracking — skipped by decision
The project works in milestone briefs (`Docs/GRAPHICS_ROADMAP.md` phases). Revisit only if sprints are adopted.

### 3c. Performance budgets
After the first physical-device baseline, set `performance.draw_call_limit` and `performance.memory_ceiling_mb`
from `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md`.
- [ ] device baseline captured
- [ ] budgets written to `project.yaml`
