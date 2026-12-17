"""Việc 12 mục 5–6: đo "bộ nhớ câu dùng chung" từ dữ liệu thật của founder (không gọi API).

Đọc mọi file bộ nhớ phụ đề (%LOCALAPPDATA%\\Subio\\memory và các thư mục Kiro đã cất tạm kiro-sao-luu-*-memory),
xếp mọi câu theo thời gian. Giả lập: câu nào đã gặp ở một video KHÁC trước đó thì coi là "đã học".
Đếm theo từng video: số câu (mỗi câu tính 1 lần cho video đó), số câu trúng bộ nhớ chung (nguyên văn / giống ≥ 90%),
tách câu ngắn (≤ 4 từ, hoặc ≤ 6 ký tự Trung–Nhật–Hàn) và câu dài.

Chạy: python bo-nho-chung.py <thư mục Subio> <file kết quả .md>
"""
import glob
import json
import os
import re
import sys
import unicodedata


def normalize(text):
    out = []
    for c in unicodedata.normalize("NFKC", text):
        cat = unicodedata.category(c)
        if c.isspace() or cat.startswith("P") or cat.startswith("S") or cat == "Cf":
            continue
        out.append(c.lower())
    return "".join(out)


def similarity(a, b):
    if not a and not b:
        return 1.0
    prev = list(range(len(b) + 1))
    for i in range(1, len(a) + 1):
        cur = [i] + [0] * len(b)
        for j in range(1, len(b) + 1):
            cur[j] = min(cur[j - 1] + 1, prev[j] + 1, prev[j - 1] + (a[i - 1] != b[j - 1]))
        prev = cur
    return 1.0 - prev[len(b)] / max(len(a), len(b))


CJK = re.compile(r"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]")


def is_short(text, key):
    if CJK.search(text):
        return len(key) <= 6
    return len(re.findall(r"[\w']+", text)) <= 4


def main():
    root, out_path = sys.argv[1:3]
    files = glob.glob(os.path.join(root, "memory", "*.jsonl")) + glob.glob(os.path.join(root, "kiro-sao-luu-*-memory", "**", "*.jsonl"), recursive=True)
    entries = {}
    titles = {}
    for f in files:
        name = os.path.basename(f)
        vid = name.rsplit("-", 1)[-1].replace(".jsonl", "")  # mã băm 8 ký tự = cùng tiêu đề video
        titles.setdefault(vid, name.rsplit("-", 1)[0])
        with open(f, encoding="utf-8") as fh:
            for line in fh:
                line = line.strip()
                if not line:
                    continue
                try:
                    e = json.loads(line)
                except json.JSONDecodeError:
                    continue
                key = normalize(e.get("original", ""))
                if not key:
                    continue
                entries[(e.get("at"), vid, key)] = (e.get("at"), vid, key, e.get("original", ""), e.get("language", "?"))
    ordered = sorted(entries.values(), key=lambda x: x[0] or "")
    learned = {}  # key -> tập video đã gặp
    per_video = {}
    for at, vid, key, text, lang in ordered:
        st = per_video.setdefault(vid, {"seen": set(), "lang": lang, "n": 0, "exact": 0, "near": 0,
                                        "short": 0, "short_hit": 0, "long": 0, "long_hit": 0})
        if key in st["seen"]:
            continue  # xem lại cùng video: không phải trường hợp "dùng chung"
        st["seen"].add(key)
        st["n"] += 1
        others = [k for k, vids in learned.items() if vids - {vid}]
        exact = key in learned and bool(learned[key] - {vid})
        near = exact
        if not near:
            for k in others:
                if abs(len(k) - len(key)) <= max(len(k), len(key)) * 0.1 and similarity(k, key) >= 0.9:
                    near = True
                    break
        st["exact"] += exact
        st["near"] += near
        short = is_short(text, key)
        st["short" if short else "long"] += 1
        if near:
            st["short_hit" if short else "long_hit"] += 1
        learned.setdefault(key, set()).add(vid)

    lines = ["| Video (theo thứ tự xem) | Tiếng | Số câu | Trúng nguyên văn | Trúng ≥ 90% | % | Câu ngắn trúng | Câu dài trúng |",
             "| --- | --- | --- | --- | --- | --- | --- | --- |"]
    tot = {"n": 0, "near": 0, "short": 0, "short_hit": 0, "long": 0, "long_hit": 0}
    first_seen = {}
    for at, vid, *_ in ordered:
        first_seen.setdefault(vid, at)
    for vid in sorted(per_video, key=lambda v: first_seen[v] or ""):
        s = per_video[vid]
        for x in tot:
            tot[x] += s[x]
        pct = 100.0 * s["near"] / max(1, s["n"])
        lines.append(f"| {titles[vid][:60]} | {s['lang']} | {s['n']} | {s['exact']} | {s['near']} | {pct:.0f}% | "
                     f"{s['short_hit']}/{s['short']} | {s['long_hit']}/{s['long']} |")
    lines.append(f"| **Tổng** | | {tot['n']} | | {tot['near']} | {100.0 * tot['near'] / max(1, tot['n']):.0f}% | "
                 f"{tot['short_hit']}/{tot['short']} | {tot['long_hit']}/{tot['long']} |")
    with open(out_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
