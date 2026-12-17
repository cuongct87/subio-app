"""Việc 12 mục 8: thử "kho câu song ngữ + tìm câu gần nhất" trên CPU (không gọi API, không cần model).

Kho: ALT (CC BY 4.0, NICT) + Tatoeba (CC BY 2.0 FR) – 2 kho có giấy phép cho dùng trong app bán (có ghi công).
Tìm câu gần nhất: so n-gram ký tự (2–3 ký tự) theo cosine, chạy trên RAM, không cần thư viện ngoài.
Với mỗi câu B3 (chữ gốc SenseVoice) ghi: câu gần nhất trong kho, bản Việt của câu đó, độ giống, thời gian tìm.

Chạy: python kho-cau.py <thư mục kho đã giải nén> <thư mục testset> <file kết quả .tsv>
Thư mục kho chứa các file OPUS dạng moses: <Kho>.<cặp>.<tiếng> (ví dụ ALT.en-vi.en / ALT.en-vi.vi).
"""
import collections
import glob
import math
import os
import sys
import time

LANGS = {"en": "en", "ja": "ja", "zh": "zh", "ko": "ko"}


def grams(text):
    t = " " + text.lower().strip() + " "
    out = collections.Counter()
    for n in (2, 3):
        for i in range(len(t) - n + 1):
            out[t[i:i + n]] += 1
    return out


def load_pairs(folder, lang):
    pairs = []
    for src in glob.glob(os.path.join(folder, f"*.{lang}")):
        base = src[: -len(lang) - 1]
        vi = base + ".vi"
        if not os.path.exists(vi) or ("-vi" not in os.path.basename(base) and "vi-" not in os.path.basename(base)):
            continue
        with open(src, encoding="utf-8") as a, open(vi, encoding="utf-8") as b:
            for x, y in zip(a, b):
                x, y = x.strip(), y.strip()
                if x and y and len(x) < 300:
                    pairs.append((x, y, os.path.basename(base).split(".")[0]))
    return pairs


class Index:
    def __init__(self, pairs):
        self.pairs = pairs
        self.vecs = []
        self.inv = collections.defaultdict(list)
        df = collections.Counter()
        raw = [grams(p[0]) for p in pairs]
        for g in raw:
            df.update(g.keys())
        n = max(1, len(pairs))
        self.idf = {k: math.log(n / (1 + v)) + 1 for k, v in df.items()}
        for i, g in enumerate(raw):
            w = {k: c * self.idf[k] for k, c in g.items()}
            norm = math.sqrt(sum(x * x for x in w.values())) or 1
            w = {k: x / norm for k, x in w.items()}
            self.vecs.append(w)
            for k in w:
                self.inv[k].append(i)

    def best(self, text):
        g = grams(text)
        q = {k: c * self.idf.get(k, 1.0) for k, c in g.items()}
        norm = math.sqrt(sum(x * x for x in q.values())) or 1
        scores = collections.defaultdict(float)
        for k, x in q.items():
            for i in self.inv.get(k, ()):
                scores[i] += (x / norm) * self.vecs[i][k]
        if not scores:
            return None, 0.0
        i = max(scores, key=scores.get)
        return self.pairs[i], scores[i]


def main():
    corpus, testset, out_path = sys.argv[1:4]
    with open(out_path, "w", encoding="utf-8") as out:
        out.write("ngon_ngu\tstt\tms\tdo_giong\tgoc\tgemini\tcau_kho\tviet_kho\tkho\n")
        summary = []
        for lang in LANGS:
            t0 = time.perf_counter()
            pairs = load_pairs(corpus, lang)
            idx = Index(pairs) if pairs else None
            build = time.perf_counter() - t0
            path = os.path.join(testset, f"gemini-text-gemini-3.5-flash-lite-{lang}.tsv")
            rows = []
            with open(path, encoding="utf-8-sig") as f:
                h = f.readline().rstrip("\n").split("\t")
                gi, vi = h.index("goc"), h.index("viet")
                for line in f:
                    p = line.rstrip("\n").split("\t")
                    if len(p) > max(gi, vi):
                        rows.append((p[gi], p[vi]))
            times, good = [], 0
            for i, (src, gem) in enumerate(rows):
                t = time.perf_counter()
                hit, score = idx.best(src) if idx else (None, 0.0)
                ms = (time.perf_counter() - t) * 1000
                times.append(ms)
                good += score >= 0.6
                out.write(f"{lang}\t{i}\t{ms:.1f}\t{score:.2f}\t{src}\t{gem}\t{hit[0] if hit else '-'}\t{hit[1] if hit else '-'}\t{hit[2] if hit else '-'}\n")
            summary.append(f"{lang}: kho {len(pairs)} cau, dung chi muc {build:.1f} s, tim trung vi {sorted(times)[len(times) // 2] if times else 0:.1f} ms, "
                           f"cau giong >= 0.6: {good}/{len(rows)}")
        out.write("\n# TONG KET\n" + "\n".join("# " + s for s in summary) + "\n")
    print("\n".join(summary))


if __name__ == "__main__":
    main()
