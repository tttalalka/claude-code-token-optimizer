#!/usr/bin/env python3
"""Claude Code PreToolUse Bash guard + transparent RTK output compression.

1. Blocks pure file-reading via Bash (`cat`, `sed -n`, `head` on source files)
   so Claude uses native `Read` (with offset/limit) instead of bypassing Read guards.
2. Transparently rewrites safe, noisy CLI commands (`git status/diff/log/show`,
   `gh pr/issue/run list/view`, `ls`, `grep`, `tsc`, `npm run typecheck`, etc.)
   through `rtk hook claude` over JSON stdin (preserving Windows path quotes and
   supporting compound `cd ... && ...` chains), WITHOUT auto-allowing permissions
   and WITHOUT touching `vitest` (`rtk vitest` breaks `vitest related`) or
   mutating remote/release actions (`git push`, `gh pr merge`, `gh release`, etc.).
"""
import json
import os
import re
import shutil
import subprocess
import sys

RTK_FALLBACK = os.path.expanduser("~/.claude/bin/rtk.exe")

# Never rewrite external/mutating commands (preserve exact approval prompts)
# and never rewrite `vitest` (`rtk vitest` prepends `run`, breaking `vitest related`,
# and `--reporter=dot` is already compact).
SKIP_REWRITE_RE = re.compile(
    r"(?:git\s+(?:push|reset|clean|checkout\s+--)|"
    r"gh\s+(?:pr\s+(?:merge|create|close|edit|review)|release\s+(?:create|delete|upload|edit)|issue\s+(?:create|close|delete|edit))|"
    r"\bvitest\b|"
    r"\brm\s+-rf\b|\bdel\s+/)",
    re.IGNORECASE,
)

PURE_READ_CMD_RE = re.compile(
    r"^\s*(?:cd\s+[^;&|]+\s*[;&]+\s*)*"
    r"(?:sed\s+-n\s+['\"]?\d+,\d+p['\"]?|cat|head\s+-n?\s*\d+)\s+"
    r"[^\s|><;$`]+\.(?:ts|tsx|js|jsx|json|md|css|html|py)\s*$",
    re.IGNORECASE,
)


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

    if data.get("tool_name") != "Bash":
        sys.exit(0)

    tool_input = data.get("tool_input") or {}
    cmd = (tool_input.get("command") or "").strip()
    if not cmd:
        sys.exit(0)

    # 1. Block pure single-file cat/sed/head reads on source files
    if PURE_READ_CMD_RE.match(cmd) and "<<" not in cmd:
        deny(
            "Token korumasi: Kaynak dosya okumak icin Bash (sed/cat/head) kullanma. "
            "Native Read aracini (offset ve limit ile) kullan."
        )

    rtk_bin = shutil.which("rtk") or (RTK_FALLBACK if os.path.isfile(RTK_FALLBACK) else None)

    # 2. Never rewrite skipped/dangerous commands, vitest, existing rtk calls, or multiline scripts
    if (
        not rtk_bin
        or cmd.startswith("rtk ")
        or " rtk " in cmd
        or "rtk.exe" in cmd
        or "\n" in cmd
        or "<<" in cmd
        or SKIP_REWRITE_RE.search(cmd)
    ):
        sys.exit(0)

    # 3. Delegate rewrite to `rtk hook claude` over JSON stdin (preserves quotes & handles rc=0/3)
    try:
        res = subprocess.run(
            [rtk_bin, "hook", "claude"],
            input=raw,
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=3,
        )
    except Exception:
        sys.exit(0)

    stdout = (res.stdout or "").strip()
    if res.returncode != 0 or not stdout:
        sys.exit(0)

    try:
        parsed = json.loads(stdout)
        hso = parsed.get("hookSpecificOutput") or {}
        upd = hso.get("updatedInput") or {}
        new_cmd = (upd.get("command") or "").strip()
        if not new_cmd or new_cmd == cmd or "\n" in new_cmd:
            sys.exit(0)
        # Defer permission approval strictly to Claude Code host (never auto-allow)
        hso.pop("permissionDecision", None)
        sys.stdout.write(json.dumps({"hookSpecificOutput": hso}, ensure_ascii=False))
    except Exception:
        sys.exit(0)

    sys.exit(0)


if __name__ == "__main__":
    main()
