#!/usr/bin/env python3
"""Claude Code PreToolUse Read guard & SessionStart(clear|compact) cache reset.

1. Reset mode (`--reset`): clears per-session read cache after /clear or /compact
   so compacted files can be re-read when needed.
2. PreToolUse Read mode:
   - Blocks full reads (no offset & no limit) on text files > 500 lines or > 30 KB,
     reporting exact line count and directing Claude to Grep/Graphify + offset/limit.
   - Blocks duplicate identical reads (same path, offset, limit, file mtime) within
     20 minutes in the same session so unchanged files stay read-once.
"""
import hashlib
import json
import os
import sys
import tempfile
import time

TTL_SECONDS = 1200  # 20 minutes safety expiry across long turns / compactions
MAX_FULL_LINES = 500
MAX_FULL_BYTES = 30_000


def cache_path_for(session_id: str) -> str:
    safe = hashlib.sha1((session_id or "default").encode("utf-8")).hexdigest()[:16]
    return os.path.join(tempfile.gettempdir(), f"claude_read_guard_{safe}.json")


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
    cpath = cache_path_for(session_id)

    if "--reset" in sys.argv:
        try:
            if os.path.exists(cpath):
                os.remove(cpath)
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

    # Skip binary/image/pdf extensions and live background task stream files (*.output, /tasks/)
    # On Windows NTFS, open background pipe handles may not flush mtime until close.
    ext = os.path.splitext(norm_path)[1].lower()
    norm_posix = norm_path.replace("\\", "/")
    if (
        ext in {".png", ".jpg", ".jpeg", ".gif", ".webp", ".ico", ".pdf", ".zip", ".exe", ".wasm", ".output"}
        or "/tasks/" in norm_posix
    ):
        sys.exit(0)

    try:
        st = os.stat(norm_path)
    except OSError:
        sys.exit(0)

    offset = tool_input.get("offset")
    limit = tool_input.get("limit")

    # 1. Block full-file reads on large files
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
                f"Tam okuma engellendi. Once Graphify veya Grep ile hedef satiri bul, "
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
                    f"Tam okuma engellendi. Once Graphify veya Grep ile hedef satiri bul, "
                    f"ardindan Read aracini offset ve limit (<=250) ile cagir."
                )

    # 2. Block duplicate identical reads when file has not changed
    now = time.time()
    cache = {}
    if os.path.exists(cpath):
        try:
            with open(cpath, "r", encoding="utf-8") as f:
                cache = json.load(f)
        except Exception:
            cache = {}

    # Prune expired entries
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
            f"bu oturumda zaten okundu ve dosya degismedi. Yeniden okumak yerine mevcut baglamdaki icerigi kullan."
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
