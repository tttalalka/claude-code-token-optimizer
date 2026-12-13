#!/usr/bin/env python3
"""Claude Code PreToolUse Bash guard (Auto-Mode safe).

1. Blocks pure file-reading via Bash (`cat`, `sed -n`, `head` on source files)
   so Claude uses native `Read` (with offset/limit) instead of bypassing Read guards.
2. Auto-Mode safety: By default, does NOT mutate `tool_input` via `updatedInput`.
   In Claude Code Auto Mode, mutating `command` in a PreToolUse hook AFTER the
   server-side Auto Mode classifier reviews the call triggers `auto_mode_reissue_asked`,
   wasting an entire extra API turn (~85k cache-read tokens) to re-submit the command.
   (Non-Auto-Mode CLI users may opt into hook-level RTK rewriting by setting
   `CLAUDE_ENABLE_RTK_REWRITE=1`, which is skipped automatically when `permission_mode == 'auto'`).
"""
import json
import os
import re
import shutil
import subprocess
import sys

RTK_FALLBACK = os.path.expanduser("~/.claude/bin/rtk.exe")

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

    # 2. Skip updatedInput mutation by default (prevents Auto Mode 2nd-turn classifier rejection)
    if os.environ.get("CLAUDE_ENABLE_RTK_REWRITE") != "1":
        sys.exit(0)
    if str(data.get("permission_mode") or "").lower() == "auto":
        sys.exit(0)

    rtk_bin = shutil.which("rtk") or (RTK_FALLBACK if os.path.isfile(RTK_FALLBACK) else None)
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
        stdout = (res.stdout or "").strip()
        if res.returncode == 0 and stdout:
            parsed = json.loads(stdout)
            hso = parsed.get("hookSpecificOutput") or {}
            new_cmd = ((hso.get("updatedInput") or {}).get("command") or "").strip()
            if new_cmd and new_cmd != cmd and "\n" not in new_cmd:
                hso.pop("permissionDecision", None)
                sys.stdout.write(json.dumps({"hookSpecificOutput": hso}, ensure_ascii=False))
    except Exception:
        pass

    sys.exit(0)


if __name__ == "__main__":
    main()
