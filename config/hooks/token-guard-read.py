#!/usr/bin/env python3
"""Claude Code PreToolUse Read guard & SessionStart(clear|compact)/PostCompact cache reset (5.6 Edition).

1. Reset mode (`--reset`): clears per-session read caches after /clear or /compact
   so compacted files can be re-read when needed.
2. Per-Agent Context Isolation (`session_id` + `agent_id`):
   Subagents (`Sonnet 5.6` `coder`, `Haiku 5.5` `Explore`) share `session_id` with the main
   `Opus 5.6` session in hook stdin JSON, yet run in separate context windows. Keying the
   duplicate-read cache on `(session_id, agent_id)` ensures parent reads NEVER falsely block
   a subagent from reading files it needs to edit.
3. PreToolUse Read mode:
   - Exempts visual/spatial/document media (`.png`, `.jpg`, `.pdf`, `.svg`, etc.) and live
     background task streams (`*.output`, `/tasks/`, `/temp/claude/`, `/tmp/claude/`, `/tool-results/`).
   - Blocks full reads (no offset & no limit) on text files > 500 lines or > 30 KB.
   - Blocks duplicate identical reads (same path, offset, limit, mtime_ns, size) within
     20 minutes inside the SAME agent context window.
"""
import glob
import hashlib
import json
import os
import sys
import tempfile
import time

TTL_SECONDS = 1200  # 20 minutes safety expiry across long turns
MAX_FULL_LINES = 500
MAX_FULL_BYTES = 30_000

EXEMPT_EXTENSIONS = {
    ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".ico", ".svg",
    ".pdf", ".zip", ".exe", ".wasm", ".output",
    ".glb", ".fbx", ".blend", ".3mf", ".usdc", ".usdz",
}


def session_prefix(session_id: str) -> str:
    safe_s = hashlib.sha1((session_id or "default").encode("utf-8")).hexdigest()[:12]
    return os.path.join(tempfile.gettempdir(), f"claude_read_guard_{safe_s}")


def cache_path_for(session_id: str, agent_id: str) -> str:
    pref = session_prefix(session_id)
    if not agent_id:
        return f"{pref}_main.json"
    safe_a = hashlib.sha1(agent_id.encode("utf-8")).hexdigest()[:10]
    return f"{pref}_sub_{safe_a}.json"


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


def main() -> None:
    try:
        raw = sys.stdin.read()
        data = json.loads(raw) if raw.strip() else {}
    except Exception:
        sys.exit(0)

    session_id = str(data.get("session_id") or "default")
    agent_id = str(data.get("agent_id") or "")

    if "--reset" in sys.argv:
        pref = session_prefix(session_id)
        for p in glob.glob(f"{pref}*.json"):
            try:
                os.remove(p)
            except OSError:
                pass
        sys.exit(0)

    if data.get("tool_name") != "Read":
        sys.exit(0)

    tool_input = data.get("tool_input") or {}
    file_path = tool_input.get("file_path")
    if not file_path or not isinstance(file_path, str):
        sys.exit(0)

    norm_path = os.path.normcase(os.path.abspath(file_path))
    if not os.path.isfile(norm_path):
        sys.exit(0)

    ext = os.path.splitext(norm_path)[1].lower()
    norm_posix = norm_path.replace("\\", "/")
    if (
        ext in EXEMPT_EXTENSIONS
        or "/tasks/" in norm_posix
        or "/temp/claude/" in norm_posix
        or "/tmp/claude/" in norm_posix
        or "/tool-results/" in norm_posix
    ):
        sys.exit(0)

    try:
        st = os.stat(norm_path)
    except OSError:
        sys.exit(0)

    offset = tool_input.get("offset")
    limit = tool_input.get("limit")

    ASCII_3D_EXTS = {".obj", ".gltf", ".stl", ".step", ".stp", ".dae", ".ply"}

    # 1. Block full-file reads on large text files (with 3D mesh-aware guidance)
    if offset is None and limit is None:
        line_count = 0
        if st.st_size > MAX_FULL_BYTES:
            try:
                with open(norm_path, "rb") as f:
                    line_count = f.read().count(b"\n") + 1
            except OSError:
                line_count = -1
            deny(
                f"Token korumasi: '{os.path.basename(file_path)}' cok buyuk "
                f"({line_count if line_count > 0 else '?'} satir, {st.st_size // 1024} KB). "
                f"Tam okuma engellendi. 3D mesh ise gltf-transform/trimesh/bpy ile ozet cikar, kod ise Graphify/Grep ile hedef satiri bul, "
                f"ardindan Read aracini offset ve limit (<=250) ile cagir."
            )
        else:
            try:
                with open(norm_path, "rb") as f:
                    line_count = f.read().count(b"\n") + 1
            except OSError:
                line_count = 0
            if line_count > MAX_FULL_LINES:
                deny(
                    f"Token korumasi: '{os.path.basename(file_path)}' {line_count} satir (> {MAX_FULL_LINES}). "
                    f"Tam okuma engellendi. 3D mesh ise gltf-transform/trimesh/bpy ile ozet cikar, kod ise Graphify/Grep ile hedef satiri bul, "
                    f"ardindan Read aracini offset ve limit (<=250) ile cagir."
                )

    # 2. Block duplicate identical reads within the SAME agent context when file has not changed
    cpath = cache_path_for(session_id, agent_id)
    now = time.time()
    cache = {}
    if os.path.exists(cpath):
        try:
            with open(cpath, "r", encoding="utf-8") as f:
                cache = json.load(f)
        except Exception:
            cache = {}

    cache = {
        k: v
        for k, v in cache.items()
        if isinstance(v, dict) and (now - v.get("ts", 0)) < TTL_SECONDS
    }

    key = f"{norm_path}:{offset}:{limit}"
    prev = cache.get(key)
    if prev and prev.get("mtime_ns") == st.st_mtime_ns and prev.get("size") == st.st_size:
        deny(
            f"Token korumasi: '{os.path.basename(file_path)}' (offset={offset}, limit={limit}) "
            f"bu baglamda zaten okundu ve dosya degismedi. Yeniden okumak yerine mevcut baglamdaki icerigi kullan."
        )

    cache[key] = {"mtime_ns": st.st_mtime_ns, "size": st.st_size, "ts": now}
    try:
        with open(cpath, "w", encoding="utf-8") as f:
            json.dump(cache, f)
    except OSError:
        pass

    sys.exit(0)


if __name__ == "__main__":
    main()
