"""
Veilstrike - error report from players' phones (Firebase Realtime Database, written by Scripts/Core/ErrorReporter.cs).

    python error_report.py                 # download, group, rank -> ErrorReport.md (in this folder) + summary
    python error_report.py --since 7       # only reports seen in the last 7 days
    python error_report.py --clear-fixed   # after a fix ships: delete the kinds listed in fixed.txt from the database

Needs (one-time, see Docs/11_Error_Reporting.md):
  - pip install google-auth requests
  - a Firebase service-account key file (Project settings > Service accounts > Generate new private key).
    Keep it OUT of the repo; point to it with the environment variable VEILSTRIKE_FIREBASE_KEY.
  - the database URL: read from Game/Assets/_Project/Resources/google-services.json (project_info.firebase_url).

What you get, most important first (players affected x times hit):
  - the message and where it happened in OUR code (file:line inside Assets/_Project/Scripts, found from the stack)
  - scenes / missions, app versions, devices, first and last seen
  - the last log lines before it on one phone (what the player was doing)
That report is what a developer - or Claude Code - reads to fix the bug.
"""
import argparse
import collections
import datetime as dt
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SCRIPTS = os.path.join(ROOT, "Game", "Assets", "_Project", "Scripts")
GS = os.path.join(ROOT, "Game", "Assets", "_Project", "Resources", "google-services.json")


def session():
    try:
        import requests
        from google.oauth2 import service_account
        from google.auth.transport.requests import AuthorizedSession
    except ImportError:
        sys.exit("Missing packages: pip install google-auth requests")
    key = os.environ.get("VEILSTRIKE_FIREBASE_KEY")
    if not key or not os.path.exists(key):
        sys.exit("Set VEILSTRIKE_FIREBASE_KEY to your Firebase service-account key file (kept outside the repo).")
    creds = service_account.Credentials.from_service_account_file(key, scopes=[
        "https://www.googleapis.com/auth/firebase.database", "https://www.googleapis.com/auth/userinfo.email"])
    return AuthorizedSession(creds)


def db_url():
    if not os.path.exists(GS):
        sys.exit(f"Missing {GS} - download it from the Firebase console first.")
    url = json.load(open(GS, encoding="utf-8")).get("project_info", {}).get("firebase_url")
    if not url:
        sys.exit("google-services.json has no firebase_url: create the Realtime Database, then download the file again.")
    return url.rstrip("/")


def source_line(stack):
    """Map the first Veilstrike frame to a file:line in Scripts (IL2CPP builds have no line numbers: method only)."""
    for line in stack.splitlines():
        m = re.search(r"Veilstrike\.([\w.]+)\.(\w+)\s*\(", line)
        if not m:
            continue
        cls, method = m.group(1).split(".")[-1], m.group(2)
        fm = re.search(r"([\w/\\]+\.cs):(\d+)", line)
        if fm:
            return f"{fm.group(1).split('Assets/')[-1]}:{fm.group(2)}  ({cls}.{method})"
        for dirpath, _, files in os.walk(SCRIPTS):
            for f in files:
                if f == cls + ".cs":
                    path = os.path.join(dirpath, f)
                    for n, text in enumerate(open(path, encoding="utf-8", errors="replace"), 1):
                        if re.search(rf"\b{re.escape(method)}\s*\(", text) and not text.strip().startswith("//"):
                            return f"{os.path.relpath(path, ROOT).replace(os.sep, '/')}:{n}  ({cls}.{method})"
                    return f"{os.path.relpath(path, ROOT).replace(os.sep, '/')}  ({cls}.{method})"
        return f"{cls}.{method}"
    return "(no Veilstrike code in the stack - engine or plugin)"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--since", type=int, default=0, help="only reports seen in the last N days")
    ap.add_argument("--clear-fixed", action="store_true")
    a = ap.parse_args()
    s, url = session(), db_url()

    if a.clear_fixed:
        path = os.path.join(HERE, "fixed.txt")
        sigs = [l.split()[0] for l in open(path, encoding="utf-8") if l.strip() and not l.startswith("#")] if os.path.exists(path) else []
        for sig in sigs:
            r = s.delete(f"{url}/errors/{sig}.json")
            print(sig, "deleted" if r.ok else f"failed {r.status_code}")
        return

    r = s.get(f"{url}/errors.json")
    r.raise_for_status()
    data = r.json() or {}
    cutoff = (dt.datetime.utcnow() - dt.timedelta(days=a.since)).timestamp() if a.since else 0
    kinds = []
    for sig, reports in data.items():
        items = [x for x in (reports or {}).values() if isinstance(x, dict) and x.get("lastSeen", 0) >= cutoff]
        if not items:
            continue
        hits = sum(int(x.get("count", 1)) for x in items)
        players = len({x.get("install") for x in items})
        first = min(x.get("firstSeen", 0) for x in items)
        last = max(x.get("lastSeen", 0) for x in items)
        newest = max(items, key=lambda x: x.get("lastSeen", 0))
        kinds.append(dict(sig=sig, hits=hits, players=players, first=first, last=last, sample=newest,
                          where=source_line(newest.get("stack", "")),
                          scenes=collections.Counter(x.get("scene") or "?" for x in items),
                          versions=collections.Counter(x.get("appVersion") or "?" for x in items),
                          devices=collections.Counter(x.get("device") or "?" for x in items)))
    kinds.sort(key=lambda k: (k["players"], k["hits"]), reverse=True)

    def when(t):
        return dt.datetime.utcfromtimestamp(t).strftime("%Y-%m-%d %H:%M") if t else "?"

    out = [f"# Veilstrike error report - {dt.datetime.now():%Y-%m-%d %H:%M}", "",
           f"{len(kinds)} kinds of error, {sum(k['hits'] for k in kinds)} hits.", ""]
    for i, k in enumerate(kinds, 1):
        smp = k["sample"]
        out += [f"## {i}. {smp.get('message', '').splitlines()[0][:160]}", "",
                f"- **Where:** `{k['where']}`",
                f"- **Players:** {k['players']}, **hits:** {k['hits']}, first {when(k['first'])}, last {when(k['last'])} (UTC)",
                f"- **Scenes:** {dict(k['scenes'].most_common(5))}  **versions:** {dict(k['versions'].most_common(3))}",
                f"- **Devices:** {dict(k['devices'].most_common(3))}",
                f"- **Signature:** `{k['sig']}` (put it in fixed.txt once fixed)", "",
                "```", smp.get("stack", "").strip()[:2500], "```", "",
                "Last log lines before it:", "```", *(smp.get("breadcrumbs") or [])[-15:], "```", ""]
    path = os.path.join(HERE, "ErrorReport.md")
    open(path, "w", encoding="utf-8", newline="\n").write("\n".join(out))
    for i, k in enumerate(kinds[:10], 1):
        print(f"{i:2d}. [{k['players']} players, {k['hits']} hits] {k['sample'].get('message', '').splitlines()[0][:90]}\n      {k['where']}")
    print(f"\nFull report: {path}")


if __name__ == "__main__":
    main()
