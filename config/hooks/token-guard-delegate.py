#!/usr/bin/env python3
"""Deterministic 3-Tier Physical Lock for Claude Code (Opus 5.6 & Sonnet 5.6 Edition):
Opus 5.6 (Architect, Visual/Spatial Inspector & Deep Synthesis) -> Sonnet 5.6 (`coder`) -> Haiku 5.5 (`Explore`).

5.6 Capability Unlocks & Quota Guarantees:
1. Pre-existing in-flight turns (`armed=False`) are 100% untouched.
2. `UserPromptSubmit` & `Stop` arm fresh per-turn counters (`read_files`, `searches`, `edit_files`).
3. Inside ANY subagent (`agent_id` or `agent_type` present, or while `subagent_active > 0`),
   ALL tools run 100% unrestricted (zero deadlock risk for `coder` or `Explore`).
4. Opus 5.6 Visual & Spatial Intelligence Unlocked:
   Images, UI screenshots, scanned document pages, SVGs, and PDFs (`.png`, `.jpg`, `.webp`, `.svg`, `.pdf`, etc.)
   NEVER count toward the Haiku text-search lock so Opus 5.6 inspects visual/spatial assets directly.
5. Opus 5.6 Deep Knowledge & Spec Synthesis Unlocked:
   Markdown/text documents (`.md`, `.txt` — specs, plans, ADRs, legal/research dossiers, PR notes) and
   ephemeral scratch/probe files (`zz_*`, `_probe_*`, `/tmp/`, `/scratchpad/`) are exempt from the 2nd-file
   Sonnet code lock so Opus 5.6 synthesizes deep documents directly.
6. Physical Haiku Exploration Lock (Codebase text discovery):
   Allows up to 10 distinct code-file reads and 10 Grep/Glob searches directly on Opus 5.6;
   physically denies the 11th distinct code read/search until `Agent(subagent_type='Explore')` (Haiku 5.5) runs.
7. Physical Sonnet 5.6 Coding Lock (Source-code edits):
   Blocks Bash inline file-patching (`python - <<`, `sed -i`, `node -e` writes); allows direct `Edit`/`Write`
   on 1 single code file (up to 5 surgical edits); physically denies touching a 2nd code file and routes
   multi-file implementation & test loops to `Agent(subagent_type='coder')` (Sonnet 5.6).
   Grants Opus 5.6 a 2-file post-review polish allowance after `coder` returns.
"""
import hashlib
import json
import os
import re
import sys
import tempfile
import time

MAX_DIRECT_OPUS_EDIT_FILES = 1
MAX_DIRECT_OPUS_SINGLE_FILE_EDITS = 5
MAX_DIRECT_OPUS_READ_FILES = 10
MAX_DIRECT_OPUS_SEARCH_CALLS = 10
MAX_POST_REVIEW_POLISH_FILES = 2
STATE_TTL_SEC = 7200

VISUAL_AND_MEDIA_EXTS = {
    ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".ico", ".svg",
    ".pdf", ".output",
    ".glb", ".fbx", ".blend", ".3mf", ".usdc", ".usdz",
}

PROSE_DOC_EXTS = {".md", ".txt"}

SPATIAL_3D_EXTS = {
    ".glsl", ".wgsl", ".hlsl", ".vert", ".frag", ".comp", ".geom", ".tesc", ".tese", ".shader",
    ".scad", ".gltf", ".obj", ".mtl", ".stl", ".step", ".stp", ".dae", ".ply", ".usd", ".usda",
}

SPATIAL_3D_PATH_RE = re.compile(
    r"(?:/(?:3d|shaders?|meshes|models|cad|blender)/|"
    r"(?:^|[_\-.])(?:3d|mesh|shader|gltf|glb|cad|scad|bpy)(?:[_\-.]|\.)|"
    r"(?:Mesh|Shader|Scene3D|Model3D)\.[a-zA-Z0-9]+$)",
    re.IGNORECASE,
)

BASH_FILE_PATCH_RE = re.compile(
    r"(?:"
    r"python3?\s+-\s*<<|"
    r"python3?\s+-c\s+.*(?:\.write\(|open\([^)]*['\"][wa]['\"])|"
    r"node\s+-e\s+.*writeFile|"
    r"\bsed\s+-i\b|"
    r"\bperl\s+-[a-zA-Z]*i"
    r")",
    re.IGNORECASE | re.DOTALL,
)

BASH_BROAD_SEARCH_RE = re.compile(
    r"^\s*(?:cd\s+[^;&|]+\s*[;&]+\s*)*(?:grep\s+-[a-zA-Z]*r|rg\s+|find\s+\S+\s+-name)",
    re.IGNORECASE,
)


def state_path(session_id: str) -> str:
    h = hashlib.sha1((session_id or "default").encode("utf-8")).hexdigest()[:16]
    return os.path.join(tempfile.gettempdir(), f"claude_3tier_lock_{h}.json")


def default_state(armed: bool = False) -> dict:
    return {
        "armed": armed,
        "read_files": [],
        "search_calls": 0,
        "edit_files": [],
        "edit_calls": 0,
        "subagent_active": 0,
        "explore_done": False,
        "coder_done": False,
        "post_review_files": [],
        "ts": time.time(),
    }


def load_state(path: str) -> dict:
    if os.path.exists(path):
        try:
            with open(path, "r", encoding="utf-8") as f:
                st = json.load(f)
            if isinstance(st, dict) and (time.time() - st.get("ts", 0)) < STATE_TTL_SEC:
                return st
        except Exception:
            pass
    return default_state(armed=False)


def save_state(path: str, st: dict) -> None:
    st["ts"] = time.time()
    try:
        with open(path, "w", encoding="utf-8") as f:
            json.dump(st, f)
    except OSError:
        pass


def deny(reason: str) -> None:
    out = {
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": reason,
        }
    }
    sys.stdout.write(json.dumps(out, ensure_ascii=False))
    sys.exit(0)


def is_common_exempt(norm_posix: str, base: str) -> bool:
    if (
        "/.claude/" in norm_posix
        or "/memory/" in norm_posix
        or "/scratchpad/" in norm_posix
        or "/tasks/" in norm_posix
        or "/temp/" in norm_posix
        or "/tmp/" in norm_posix
        or "/tool-results/" in norm_posix
    ):
        return True
    if base.startswith("zz_") or base.startswith("_probe_"):
        return True
    return False


def is_exempt_read_path(file_path: str) -> bool:
    norm = os.path.normcase(os.path.abspath(file_path)).replace("\\", "/")
    base = os.path.basename(norm)
    ext = os.path.splitext(base)[1].lower()
    if ext in VISUAL_AND_MEDIA_EXTS:
        return True
    if is_common_exempt(norm, base):
        return True
    if base in ("agents.md", "claude.md", "readme.md", "changelog.md"):
        return True
    return False


def is_exempt_write_path(file_path: str) -> bool:
    raw_posix = file_path.replace("\\", "/")
    norm = os.path.normcase(os.path.abspath(file_path)).replace("\\", "/")
    base = os.path.basename(norm)
    ext = os.path.splitext(base)[1].lower()
    if ext in PROSE_DOC_EXTS or ext in VISUAL_AND_MEDIA_EXTS or ext in SPATIAL_3D_EXTS:
        return True
    if SPATIAL_3D_PATH_RE.search(raw_posix):
        return True
    if is_common_exempt(norm, base):
        return True
    return False


def main() -> None:
    try:
        raw = sys.stdin.read()
        data = json.loads(raw) if raw.strip() else {}
    except Exception:
        sys.exit(0)

    session_id = str(data.get("session_id") or "default")
    spath = state_path(session_id)
    event = data.get("hook_event_name") or ""

    # 1. Arm fresh state on UserPromptSubmit OR on Stop
    if "--arm" in sys.argv or event in ("UserPromptSubmit", "Stop"):
        if event == "Stop" and not load_state(spath).get("armed"):
            sys.exit(0)
        save_state(spath, default_state(armed=True))
        sys.exit(0)

    # 2. Subagent calls (`coder` on Sonnet 5.6 or `Explore` on Haiku 5.5) ALWAYS run 100% unrestricted
    if data.get("agent_id") or data.get("agent_type"):
        sys.exit(0)

    st = load_state(spath)
    if not st.get("armed"):
        sys.exit(0)

    tool_name = data.get("tool_name") or ""
    tool_input = data.get("tool_input") or {}

    # 3. Track Agent(`Explore` / `coder`) dispatch & completion
    if tool_name in ("Agent", "Task"):
        sub_type = str(tool_input.get("subagent_type") or "").lower()
        sub_model = str(tool_input.get("model") or "").lower()
        is_coder = sub_type == "coder" or "sonnet" in sub_model
        is_explore = sub_type == "explore" or "haiku" in sub_model or not is_coder

        if event == "PreToolUse":
            st["subagent_active"] = int(st.get("subagent_active", 0)) + 1
            save_state(spath, st)
        elif event in ("PostToolUse", "PostToolUseFailure"):
            st["subagent_active"] = max(0, int(st.get("subagent_active", 1)) - 1)
            if is_coder:
                st["coder_done"] = True
                st["post_review_files"] = []
            if is_explore:
                st["explore_done"] = True
            save_state(spath, st)
        sys.exit(0)

    if event != "PreToolUse":
        sys.exit(0)

    if int(st.get("subagent_active", 0)) > 0:
        sys.exit(0)

    # 4. Physical Haiku Exploration Lock (Codebase text reads & Grep/Glob; images/PDFs exempt for Opus 5.6 vision)
    if not st.get("explore_done") and not st.get("coder_done"):
        if tool_name == "Read":
            fp = tool_input.get("file_path")
            if fp and isinstance(fp, str) and not is_exempt_read_path(fp):
                norm = os.path.normcase(os.path.abspath(fp))
                rfiles = list(st.get("read_files") or [])
                if norm not in rfiles:
                    if len(rfiles) >= MAX_DIRECT_OPUS_READ_FILES:
                        deny(
                            f"Fiziksel Haiku kesif kilidi: Ana Opus 5.6 oturumunda simdiden "
                            f"{MAX_DIRECT_OPUS_READ_FILES} farkli kod dosyasi okudun. "
                            f"{MAX_DIRECT_OPUS_READ_FILES + 1}. dosya ('{os.path.basename(fp)}') ve kalan genis kod tabani taramasini "
                            f"ana baglami sisirmemek icin tek bir net soru listesiyle "
                            f"Agent(subagent_type='Explore') (Haiku 5.5) alt ajanina devret. "
                            f"(Not: gorsel/PDF incelemeleri bu sayactan muaftir.)"
                        )
                    rfiles.append(norm)
                    st["read_files"] = rfiles
                    save_state(spath, st)
            sys.exit(0)

        if tool_name in ("Grep", "Glob"):
            sc = int(st.get("search_calls", 0))
            if sc >= MAX_DIRECT_OPUS_SEARCH_CALLS:
                deny(
                    f"Fiziksel Haiku arama kilidi: Ana Opus 5.6 oturumunda {MAX_DIRECT_OPUS_SEARCH_CALLS} "
                    f"arama yaptin. Daha genis dosya/sembol aramalarini tek seferde "
                    f"Agent(subagent_type='Explore') (Haiku 5.5) alt ajanina devret."
                )
            st["search_calls"] = sc + 1
            save_state(spath, st)
            sys.exit(0)

    # 5. Bash checks: block inline Python/Node/sed file patching AND broad Bash grep bypasses
    if tool_name == "Bash":
        cmd = str(tool_input.get("command") or "")
        if BASH_FILE_PATCH_RE.search(cmd):
            deny(
                "Fiziksel Sonnet 5.6 kilidi: Bash uzerinden python/node/sed ile kaynak dosya yamama yasak. "
                "Tek dosyalik duzeltmede native Edit kullan; 2+ kod dosyalik veya kapsamli kodlama + test "
                "islerini ise Agent(subagent_type='coder') (Sonnet 5.6) alt ajanina devret."
            )
        if not st.get("explore_done") and not st.get("coder_done") and BASH_BROAD_SEARCH_RE.match(cmd):
            sc = int(st.get("search_calls", 0))
            if sc >= MAX_DIRECT_OPUS_SEARCH_CALLS:
                deny(
                    "Fiziksel Haiku arama kilidi: Bash uzerinden genis grep/find taramasi yerine "
                    "Agent(subagent_type='Explore') (Haiku 5.5) alt ajanini kullan."
                )
            st["search_calls"] = sc + 1
            save_state(spath, st)
        sys.exit(0)

    # 6. Physical Sonnet 5.6 Coding Lock (`Edit` / `Write` on code files; .md/.txt docs exempt for Opus 5.6 synthesis)
    if tool_name in ("Edit", "Write"):
        fp = tool_input.get("file_path")
        if not fp or not isinstance(fp, str) or is_exempt_write_path(fp):
            sys.exit(0)

        norm = os.path.normcase(os.path.abspath(fp))

        if st.get("coder_done"):
            post_files = list(st.get("post_review_files") or [])
            if norm not in post_files:
                if len(post_files) >= MAX_POST_REVIEW_POLISH_FILES:
                    deny(
                        f"Fiziksel Sonnet 5.6 devir kilidi: Denetim sonrasi {MAX_POST_REVIEW_POLISH_FILES} kod dosyasindan "
                        f"fazla ek kodlama ('{os.path.basename(fp)}') gerekiyorsa yeni faz olarak taze bir "
                        f"Agent(subagent_type='coder') (Sonnet 5.6) alt ajanina devret."
                    )
                post_files.append(norm)
                st["post_review_files"] = post_files
                save_state(spath, st)
            sys.exit(0)

        efiles = list(st.get("edit_files") or [])
        ecalls = int(st.get("edit_calls", 0))

        if norm not in efiles and len(efiles) >= MAX_DIRECT_OPUS_EDIT_FILES:
            deny(
                f"Fiziksel Sonnet 5.6 devir kilidi: Opus 5.6 dogrudan en fazla {MAX_DIRECT_OPUS_EDIT_FILES} tekil "
                f"kod dosyasinda hizli duzeltme yapabilir (.md/.txt dokumanlar muaftir). 2. kod dosyasini "
                f"('{os.path.basename(fp)}') ve kalan kodlama + test adimlarini mimari spesifikasyonla "
                f"Agent(subagent_type='coder') (Sonnet 5.6) alt ajanina devret; Sonnet bitirip dondugunde "
                f"git diff ve son testleri sen denetle."
            )

        if ecalls >= MAX_DIRECT_OPUS_SINGLE_FILE_EDITS:
            deny(
                f"Fiziksel Sonnet 5.6 devir kilidi: Tek kod dosyasinda {MAX_DIRECT_OPUS_SINGLE_FILE_EDITS}'ten fazla "
                f"ardisik Edit adimi tespit edildi. Kapsamli kodlama ve test dongusunu "
                f"Agent(subagent_type='coder') (Sonnet 5.6) alt ajanina devret."
            )

        if norm not in efiles:
            efiles.append(norm)
        st["edit_files"] = efiles
        st["edit_calls"] = ecalls + 1
        save_state(spath, st)

    sys.exit(0)


if __name__ == "__main__":
    main()
