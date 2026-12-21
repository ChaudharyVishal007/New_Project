#!/usr/bin/env python3
"""CC0 audio sourcing helper for brief 3 (audio). CC0 only (decision 2026-12-21).

  search   python3 Tools/Audio/freesound_cc0.py search "diesel bus idle" [more queries...] > candidates.json
  fetch    python3 Tools/Audio/freesound_cc0.py fetch <sound page URL> <out dir>

search: Freesound web search with the CC0 licence filter, then each sound's own page is read and kept only if the page
itself links the CC0 deed (the filter alone is not trusted). Prints title, author, duration, sample rate, tags, preview.
fetch: re-checks CC0 on the page, downloads the high-quality preview (Ogg Vorbis if present, else MP3) and prints a
register line (URL, author, licence, date, SHA-256). Freesound originals need an account; previews do not.

Network: plain HTTPS GETs with a generic user agent and a 1 s pause between requests; no account, no personal data.
Observations only: it reports what the pages say, it does not choose sounds.
"""
import datetime, hashlib, html, json, os, re, sys, time, urllib.parse, urllib.request

UA = "offline-game-audio-research/1.0"
CC0 = "creativecommons.org/publicdomain/zero/1.0"


def get(url, binary=False):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=60) as r:
        data = r.read()
    time.sleep(1.0)
    return data if binary else data.decode("utf-8", "replace")


def page_info(url):
    s = get(url)
    title = re.search(r"<title>Freesound - (.*?) by (.*?)</title>", s, re.S)
    tags = sorted(set(re.findall(r'href="/browse/tags/([^/"]+)/"', s)))
    previews = sorted(set(re.findall(r"https://cdn\.freesound\.org/previews/[^\"']+-hq\.(?:ogg|mp3)", s)))
    dur = re.search(r'data-duration="([0-9.]+)"', s)
    rate = re.search(r"([0-9.]+) kHz", s)
    desc = re.search(r'id="soundDescriptionSection"(.*?)</div>', s, re.S)
    return {
        "url": url,
        "title": html.unescape(title.group(1).strip()) if title else "?",
        "author": html.unescape(title.group(2).strip()) if title else "?",
        "cc0": CC0 in s,
        "licence_links": sorted(set(re.findall(r"creativecommons\.org/[a-z/0-9.]+", s))),
        "duration_s": float(dur.group(1)) if dur else None,
        "khz": rate.group(1) if rate else None,
        "tags": tags[:20],
        "description": re.sub(r"\s+", " ", html.unescape(re.sub("<[^>]+>", " ", desc.group(1)))).strip()[:300] if desc else "",
        "previews": previews,
    }


def search(queries):
    seen, out = set(), []
    for q in queries:
        u = "https://freesound.org/search/?" + urllib.parse.urlencode({"q": q, "f": 'license:"Creative Commons 0"'})
        for path in dict.fromkeys(re.findall(r'href="(/people/[^"]+/sounds/[0-9]+/)"', get(u))):
            if path in seen:
                continue
            seen.add(path)
            info = page_info("https://freesound.org" + path)
            info["query"] = q
            if info["cc0"]:
                out.append(info)
    json.dump(out, sys.stdout, indent=1, ensure_ascii=False)


def fetch(url, out_dir):
    info = page_info(url)
    if not info["cc0"]:
        sys.exit(f"NOT CC0 on its page, skipped: {url} ({info['licence_links']})")
    pv = [p for p in info["previews"] if p.endswith(".ogg")] or info["previews"]
    if not pv:
        sys.exit(f"no preview on page: {url}")
    data = get(pv[0], binary=True)
    os.makedirs(out_dir, exist_ok=True)
    sid = re.search(r"/(?:sounds|s)/([0-9]+)/", url).group(1)
    path = os.path.join(out_dir, f"fs{sid}{os.path.splitext(pv[0])[1]}")
    with open(path, "wb") as f:
        f.write(data)
    info.update(file=path, preview=pv[0], sha256=hashlib.sha256(data).hexdigest(), bytes=len(data),
                retrieved=datetime.date.today().isoformat(), licence="CC0 1.0")
    json.dump(info, sys.stdout, indent=1, ensure_ascii=False)


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "search":
        search(sys.argv[2:])
    elif len(sys.argv) == 4 and sys.argv[1] == "fetch":
        fetch(sys.argv[2], sys.argv[3])
    else:
        sys.exit(__doc__)
