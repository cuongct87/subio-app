"""Chấm bench.py: so bản dịch máy với bản tham chiếu Gemini.
Dùng độ tương đồng unigram (từ) sau chuẩn hóa thường + bỏ dấu — đủ so sánh tương đối giữa các model.
"""
import csv, re, statistics, sys, unicodedata

def norm(s):
    if not s: return set()
    s = unicodedata.normalize("NFD", s.lower())
    s = "".join(c for c in s if unicodedata.category(c) != "Mn")
    return set(re.findall(r"[a-z0-9]+", s))

def f1(a, b):
    if not a and not b: return 1.0
    if not a or not b: return 0.0
    p, r = len(a & b) / len(a), len(a & b) / len(b)
    return 2 * p * r / (p + r) if p + r else 0.0

def main(tsv):
    rows = []
    with open(tsv, encoding="utf-8") as f:
        rd = csv.reader(f, delimiter="\t")
        header = next(rd)
        for parts in rd:
            if len(parts) < 7 or not parts[3].isdigit():
                continue
            rows.append(dict(zip(header, parts[:7])))
    # gom theo ung_vien x ngon_ngu
    groups = {}
    for r in rows:
        groups.setdefault((r["ung_vien"], r["ngon_ngu"]), []).append(r)
    print(f"{'model':<14} {'lang':<4} {'n':>3} {'sim':>6} {'ms_p50':>7} {'ms_max':>7}")
    for (m, lg), rs in sorted(groups.items()):
        rs = [r for r in rs if r.get("ms")]
        if not rs: continue
        sims = [f1(norm(r["gemini"]), norm(r["may"])) for r in rs]
        ms = sorted(int(r["ms"]) for r in rs)
        p50 = ms[len(ms)//2] if ms else 0
        print(f"{m:<14} {lg:<4} {len(rs):>3} {statistics.mean(sims):6.3f} {p50:>7} {ms[-1]:>7}")
    print("\n=== trung binh theo model ===")
    models = {}
    for (m, lg), rs in groups.items():
        models.setdefault(m, []).extend(
            f1(norm(r["gemini"]), norm(r["may"])) for r in rs if r.get("ms"))
    for m, sims in sorted(models.items(), key=lambda x: -statistics.mean(x[1])):
        print(f"{m:<14} sim={statistics.mean(sims):.3f}  n={len(sims)}")

if __name__ == "__main__":
    main(sys.argv[1])
