# Automotive tooling research (13 repositories)

2026-12-22. Each repository's metadata, licence and file tree were read through the GitHub API, and its README and key
files were downloaded and searched. This machine: **Apple M1, 16 GB, 8-core GPU, Metal; no NVIDIA GPU**. Blender 5.2.3 LTS
and Claude Code are installed. Nothing was installed or cloned.

## Summary

| Repository | What it really is | Licence | Runs on this Mac | Needs paid keys | Verdict |
|---|---|---|---|---|---|
| [threedle/ll3m](https://github.com/threedle/ll3m) (LL3M) | A thin **client**: Blender add-on, headless runner, login. The multi-agent system (planner, coder, critic, BlenderRAG) runs on the authors' **server**, which sends bpy scripts back | "Demonstration License": **non-commercial academic and evaluation only**, accepted by use | client yes | account login, 5 requests per day; prompts leave the machine | **Not used** (licence, online, EULA). Its *architecture* (coder + independent visual critic + iteration) is reproduced locally with our agents |
| WaiGenie/BlenderMCP-AI-AGNO-agent | Agno agent + BlenderMCP, 6 files | **none** (all rights reserved) | — | **GEMINI_API_KEY** | **Not used** |
| Kiet1308/blender-mcp-multi-agent | MCP server + Blender extension (4.2 to 5.2), headless multi-agent skill, install scripts (PowerShell) | MIT | yes (Python, Blender 5.2) | no (works through Claude Code / Codex) | Option for live GUI control; not needed for headless builds |
| rotembab/claude-blender-integration | **Claude Code plugin**: MCP server, Blender add-on (4.2+), `blender-artist` subagent, build-planning skill | MIT | yes | no (Claude Code is the model) | **Best MCP option** if live Blender GUI control is wanted; not installed (see below) |
| proyecto26/blender-ai-plugin | Claude Code / Codex plugin: 98 skills (vehicle-artist, hard-surface, realistic-style, retopology, lod-pipeline, qa-review, unity-export ...), an orchestrator agent, evals | MIT | yes (Blender 5.2+) | no | **Used as reference**: its vehicle, hard-surface and QA checklists match our pipeline; nothing new for realism |
| shefq/blendrelay-mcp | Blender add-on + MCP server for prompt-based modelling (Blender 4.5+) | MIT | yes | no | Option for live GUI control; not needed |
| halilogia/Blender-Copilot | In-Blender AI agent (OpenAI-compatible, Anthropic API, Ollama, local CLIs), MCP bridge, skills incl. `blender-vehicle-artist` | **GPL-3.0** | yes (Blender 5.2) | its in-Blender agent needs an API key or a local model | **Not used**; its vehicle skill is a generic box-and-boolean blockout guide (read only; GPL text not copied) |
| PoBruno/mcp-blender-agent | MCP server with many handlers (modelling, rigging, materials), `aaa-modeling` skill (Blender 4.2+) | MIT | yes | no | Option; its skills are checklists |
| microsoft/TRELLIS | Image/text-to-3D generator | MIT (code) | **no**: NVIDIA GPU with 16 GB+, CUDA, tested only on Linux | no | **Cannot run here** |
| microsoft/TRELLIS.2 | Next-generation image-to-3D | MIT (code) | **no**: NVIDIA GPU with 24 GB+, CUDA 12.4, Linux | no | **Cannot run here** |
| Hasasasaki/photo-to-mesh | GUI around Hunyuan3D 2.1 / 2mv, SAM 3, photogrammetry and 2DGS routes | MIT (wrapper); Hunyuan3D under Tencent's licence, SAM under Meta's | **no**: NVIDIA CUDA, Linux (validated on RTX 5090) | no | **Cannot run here**; photogrammetry needs many photos of one physical car, which we do not have |
| Donchitos/Claude-Code-Game-Studios | The studio framework already in this project | MIT | yes | no | **In use**: upstream latest v1.3.0 (9 Nov) equals ours (adopted 14 Dec); the new agents follow its format |
| REA (`~/Documents/All Documents/REA`) | Software reverse engineering (binaries, APKs, browsers, firmware) | MIT | yes | no | **Used** for an APK size inventory (`Docs/REA_REPOSITORY_AUDIT.md`); no 3D capability |

## Decisions

1. **Modelling engine: our own headless Blender pipeline** (`Docs/VEHICLE_PIPELINE.md`). Headless `bpy` already gives
   full Blender control, is reproducible from the spec, and runs vehicles in separate processes (no shared GUI session).
   An MCP server adds live control of an open Blender window; it does not add modelling quality.
2. **Multi-agent loop: Claude Code subagents** (`Docs/AUTOMOTIVE_STUDIO.md`), modelled on LL3M's idea of a coder and an
   independent visual critic, running locally on the user's Claude Code subscription. No API keys.
3. **Image-to-3D: not available** on this machine (all three need NVIDIA CUDA). Geometry comes from measured photos and
   published dimensions instead. A generated mesh would in any case need measurement before it could be trusted.
4. **Blender MCP (optional, not installed):** if the user wants live GUI control, the best fit is
   `rotembab/claude-blender-integration` (MIT, Claude Code plugin, no key). Installing it means downloading its add-on
   and server (an external download), so it waits for the user's yes.
5. **Realism comes from references and craft, not from any of these tools.** None of the repositories contains
   automotive-grade modelling knowledge beyond general checklists. The quality lever is the measured-reference workflow
   with an independent visual QA loop.
