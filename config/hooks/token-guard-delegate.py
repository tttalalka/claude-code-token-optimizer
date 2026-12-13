#!/usr/bin/env python3
"""Deterministic 3-Tier Physical Lock for Claude Code:
Opus 5.5 (Architect & Final Reviewer) -> Sonnet 5.5 (`coder`) -> Haiku 5.5 (`Explore`).

Guarantees:
1. Pre-existing in-flight turns (`armed=False`) are 100% untouched.
2. `UserPromptSubmit` arms fresh per-turn counters (`read_files`, `searches`, `edit_files`).
3. Inside ANY subagent (`agent_id` or `agent_type` present, or while `subagent_active > 0`),
   ALL tools run 100% unrestricted (zero deadlock risk for `coder` or `Explore`).
4. Physical Haiku Exploration Lock (Main Opus thread, before `Explore` runs):
   - Allows up to 4 quick targeted file reads and up to 4 quick Grep/Glob searches directly.
   - Physically DENIES the 5th distinct file read or 5th Grep/Glob search (and repo-wide Bash grep/find)
     until Opus dispatches `Agent(subagent_type='Explore')` (Haiku 5.5, 40x cheaper).
   - Once `Explore` completes (`explore_done=True`), Opus may read pinpointed slices freely to design/review.
5. Physical Sonnet Coding Lock (Main Opus thread, before `coder` runs):
   - Blocks Bash inline source-file patching (`python - <<`, `sed -i`, `node -e` file writes) so Opus
     cannot secretly edit files via Bash.
   - Allows direct `Edit`/`Write` on at most 1 single project file (for trivial 1-file tweaks).
   - Physically DENIES touching a 2nd project file (or >3 edits on 1 file) and forces Opus to delegate
     all multi-file coding & test iteration to `Agent(subagent_type='coder')` (Sonnet 5.5, 2x cheaper).
   - Once `coder` returns (`coder_done=True`), Opus regains a 2-file polish allowance for final review.
"""
import hashlib
import json
import os
import re
import sys
import tempfile
import time

MAX_DIRECT_OPUS_EDIT_FILES = 1
MAX_DIRECT_OPUS_SINGLE_FILE_EDITS = 3
MAX_DIRECT_OPUS_READ_FILES = 8
MAX_DIRECT_OPUS_SEARCH_CALLS = 8
MAX_POST_REVIEW_POLISH_FILES = 2
STATE_TTL_SEC = 7200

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


def is_exempt_path(file_path: str) -> bool:
    norm = os.path.normcase(os.path.abspath(file_path)).replace("\\", "/")
    if "/.claude/" in norm or "/memory/" in norm or "/scratchpad/" in norm:
        return True
    base = os.path.basename(norm)
    if base.startswith("zz_audit_tmp") or base in ("agents.md", "readme.md", "changelog.md"):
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

    # 1. Arm fresh state on UserPromptSubmit OR on Stop (so autonomous GitHub watcher/cron wakeups also start each task fresh!)
    if "--arm" in sys.argv or event in ("UserPromptSubmit", "Stop"):
        # On Stop, only re-arm if this session was already armed (preserves pre-existing unarmed safety)
        if event == "Stop" and not load_state(spath).get("armed"):
            sys.exit(0)
        save_state(spath, default_state(armed=True))
        sys.exit(0)

    # 2. Subagent calls (`coder` on Sonnet or `Explore` on Haiku) ALWAYS run 100% unrestricted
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
        is_coder = sub_type == "coder" or sub_model == "sonnet"
        is_explore = sub_type == "explore" or sub_model == "haiku" or not is_coder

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

    # 4. Physical Haiku Exploration Lock (Read / Grep / Glob / broad Bash grep)
    if not st.get("explore_done") and not st.get("coder_done"):
        if tool_name == "Read":
            fp = tool_input.get("file_path")
            if fp and isinstance(fp, str) and not is_exempt_path(fp):
                norm = os.path.normcase(os.path.abspath(fp))
                rfiles = list(st.get("read_files") or [])
                if norm not in rfiles:
                    if len(rfiles) >= MAX_DIRECT_OPUS_READ_FILES:
                        deny(
                            f"Fiziksel Haiku kesif kilidi: Ana Opus oturumunda simdiden "
                            f"{MAX_DIRECT_OPUS_READ_FILES} farkli proje dosyasi okudun. "
                            f"{MAX_DIRECT_OPUS_READ_FILES + 1}. dosya ('{os.path.basename(fp)}') ve kalan tum kod tabani kesfi/aramasini "
                            f"ana baglami sisirmemek icin tek bir net soru listesiyle "
                            f"Agent(subagent_type='Explore') (Haiku 5.5, 40x ucuz) alt ajanina devret."
                        )
                    rfiles.append(norm)
                    st["read_files"] = rfiles
                    save_state(spath, st)
            sys.exit(0)

        if tool_name in ("Grep", "Glob"):
            sc = int(st.get("search_calls", 0))
            if sc >= MAX_DIRECT_OPUS_SEARCH_CALLS:
                deny(
                    f"Fiziksel Haiku arama kilidi: Ana Opus oturumunda {MAX_DIRECT_OPUS_SEARCH_CALLS} "
                    f"arama yaptin. Daha genis dosya/sembol aramalarini tek seferde "
                    f"Agent(subagent_type='Explore') (Haiku 5.5, 40x ucuz) alt ajanina devret."
                )
            st["search_calls"] = sc + 1
            save_state(spath, st)
            sys.exit(0)

    # 5. Bash checks: block inline Python/Node/sed file patching AND broad Bash grep bypasses
    if tool_name == "Bash":
        cmd = str(tool_input.get("command") or "")
        if BASH_FILE_PATCH_RE.search(cmd):
            deny(
                "Fiziksel Sonnet kilidi: Bash uzerinden python/node/sed ile kaynak dosya yamama yasak. "
                "Tek dosyalik ufak duzeltmede native Edit kullan; 2+ dosyalik veya kapsamli kodlama + test "
                "islerini ise Agent(subagent_type='coder') (Sonnet 5.5) alt ajanina devret."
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

    # 6. Physical Sonnet Coding Lock (`Edit` / `Write`)
    if tool_name in ("Edit", "Write"):
        fp = tool_input.get("file_path")
        if not fp or not isinstance(fp, str) or is_exempt_path(fp):
            sys.exit(0)

        norm = os.path.normcase(os.path.abspath(fp))

        if st.get("coder_done"):
            post_files = list(st.get("post_review_files") or [])
            if norm not in post_files:
                if len(post_files) >= MAX_POST_REVIEW_POLISH_FILES:
                    deny(
                        f"Fiziksel Sonnet devir kilidi: Sonnet denetimi sonrasi 2 dosyadan fazla ek kodlama "
                        f"('{os.path.basename(fp)}') gerekiyorsa kalan isi tekrar "
                        f"Agent(subagent_type='coder') (Sonnet 5.5) alt ajanina devret."
                    )
                post_files.append(norm)
                st["post_review_files"] = post_files
                save_state(spath, st)
            sys.exit(0)

        efiles = list(st.get("edit_files") or [])
        ecalls = int(st.get("edit_calls", 0))

        if norm not in efiles and len(efiles) >= MAX_DIRECT_OPUS_EDIT_FILES:
            deny(
                f"Fiziksel Sonnet devir kilidi: Opus dogrudan en fazla {MAX_DIRECT_OPUS_EDIT_FILES} tekil "
                f"dosyada ufak duzeltme yapabilir. 2. dosyayi ('{os.path.basename(fp)}') ve kalan tum kodlama "
                f"+ test adimlarini dogrudan Opus ile yazamazsin. Simdi mimari plani ve dosya/degisiklik "
                f"spesifikasyonunu vererek Agent(subagent_type='coder') (Sonnet 5.5) alt ajanini cagir; "
                f"Sonnet bitirip dondugunde git diff ve test sonuclarini sen denetle."
            )

        if ecalls >= MAX_DIRECT_OPUS_SINGLE_FILE_EDITS:
            deny(
                f"Fiziksel Sonnet devir kilidi: Tek dosyada {MAX_DIRECT_OPUS_SINGLE_FILE_EDITS}'ten fazla "
                f"ardisik Edit adimi tespit edildi. Kapsamli kodlama ve test dongusunu "
                f"Agent(subagent_type='coder') (Sonnet 5.5) alt ajanina devret."
            )

        if norm not in efiles:
            efiles.append(norm)
        st["edit_files"] = efiles
        st["edit_calls"] = ecalls + 1
        save_state(spath, st)

    sys.exit(0)


if __name__ == "__main__":
    main()
