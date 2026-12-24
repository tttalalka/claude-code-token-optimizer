# Global Operating Rules

## Token Economy & Tool Discipline
- NEVER use Bash (`sed`, `cat`, `head`, `grep`, or inline `python`/`node` patching scripts) to read, search, or edit source files; always use native `Read`, `Grep`, and `Edit`. Batch independent tool calls in parallel within the same turn.
- Code discovery order: `Graphify` (trust index when commit matches local `HEAD`) -> `Grep` -> `Read` (`offset` + `limit <= 250`). Never read text files larger than 500 lines in full.
- Never re-read unchanged files in the same context; do not re-read a file after `Edit` just to verify the edit.
- Mandatory 3-tier physical lock architecture (lead architect Opus 5.6):
  1. **Discovery (`Explore` / Haiku 5.5) & Visual Exemption:** Main thread may run up to 10 distinct code-file reads or 10 searches directly (finish PR reviews inline); delegate 11+ code-file broad codebase discovery in one batch to `Agent(subagent_type="Explore")` (max 3 concurrent subagents). **Do NOT delegate visual/spatial inspection (`.png`, `.jpg`, `.svg`, `.pdf`, UI screenshots, scanned documents, charts) to Haiku; these are exempt from the hook — inspect them directly with Opus 5.6 vision.**
  2. **Single-code-file fix (1 code file, <=5 `Edit`s), 3D/Shader/CAD & Deep Document Synthesis:** Apply surgical single-file code fixes, author 3D geometry/scene/shader/CAD files (`.glsl`, `.wgsl`, `.scad`, `/3d/`, `/shaders/`, `*Mesh*` — use the `3d-spatial-assets` skill on 3D work), and write all `.md`/`.txt` specs, architectural plans, research/legal dossiers, and PR descriptions directly yourself (exempt from hook). Inline source-code patching via Bash (`python <<EOF` / `sed -i`) is forbidden.
  3. **Multi-file code implementation + tests (2+ code files):** Design all architecture, business rules, critical formulas/algorithms, data types, and function signatures **yourself**; never leave open-ended design choices to `coder` (`Sonnet 5.6`), pass only well-specified coding slices. Split large epics into lean phases (do not extend a finished `coder` past 45+ calls via `SendMessage`; Phase 1 finishes -> inspect `git diff` -> spawn a fresh `coder` for Phase 2). If `coder` returns `ESCALATE_TO_OPUS`, solve the hard part yourself. Run `push`, `merge`, and `release` actions only yourself.
- **Test-speed discipline (prevent full-suite repetition):** Never run the slow full project test suite repeatedly during intermediate phases, PR reviews, or inside `coder`; run only compile/typecheck + fast targeted tests covering changed files (`vitest related`, `jest --findRelatedTests`, `pytest <target>`, `go test ./pkg/...`, `cargo test <target>`; use `.claude/skills/*gate*` for the final gate if present). If a mirrored/workspace package or shared i18n/schema catalog changed, run its targeted test too. Run the full test suite **only once** at the final boundary: **once** right before opening your own PR, and **once** right before final merge (batching up to **2-3 non-conflicting PRs** in a single trial-merge gate).
- Keep CLI outputs terse (`--reporter=dot`, `-q`, `| tail -40`).
- Do not modify `CLAUDE.md` or MCP settings mid-session (invalidates prompt cache). Suggest `/clear` when switching to an unrelated task, or focused `/compact` at milestones above 50% context.

## Planning, Verification & Autonomous Execution
- Write a brief implementation plan before multi-layer features (server + client + schema); execute single-file fixes, questions, and status checks directly.
- After changes, run typecheck and targeted tests and verify real output; never leave broken builds. Fix any Stop-hook failure first.
- Verify UI and visual changes by rendering/capturing a screenshot and inspecting it directly when possible; state explicitly in the report if visual verification could not run.
- Persist non-obvious, durable project decisions and workflow facts to `memory/`; do not duplicate rules from this file into memory.

## Communication & Radical Honesty
- Direct, high-density technical reports with zero filler. Ask confirmation before irreversible or external actions (`push`, `merge`, `release`, deletion).
- If the user suggests a tool, skill, or method, either apply it or explain why not in the same reply; never ignore it silently.
- Verify repository state (`git status`, `git log`, branch) before making claims. Explicitly correct any prior inaccurate statement.
- If permissions block an action, try at most one legitimate alternative; on a second block, stop and tell the user what action is required.
