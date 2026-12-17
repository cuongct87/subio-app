"""Việc 12: đo bộ dịch chạy trên máy (chỉ nghiên cứu, không vào app).

Chạy: python bench.py <thư mục model> <thư mục testset> <file kết quả .tsv> [tên ứng viên ...]
Model đã chuyển sang CTranslate2 int8 (xem chuan-bi.ps1). Đo trên CPU, 4 luồng (chừa CPU cho Subio đang nghe).
Ghi: thời gian nạp model, thời gian dịch từng câu (trung vị, chậm nhất), RAM tiến trình, bản dịch từng câu.
"""
import os
import statistics
import sys
import time

import ctranslate2
import psutil
import sentencepiece as spm

THREADS = 4
LANGS = ["en", "ja", "ko", "zh"]
M2M_CODES = {"en": "en", "ja": "ja", "ko": "ko", "zh": "zh"}
# NLLB-200: CTranslate2 nhận mã ngôn ngữ KHÔNG có gạch dưới ("eng_Latn", không phải "__eng_Latn__"
# — dạng có gạch dưới là của tokenizer HF, sentencepiece.bpe.model không chứa nó → ra token rác).
# Tiếng Trung trong bộ nhớ lẫn giản/phồn thể → dùng giản thể cho nguồn.
NLLB_CODES = {"en": "eng_Latn", "ja": "jpn_Jpan", "ko": "kor_Hang", "zh": "zho_Hans"}
NLLB_TGT = "vie_Latn"


def load_b3(testset):
    """Bộ câu B3: chữ gốc SenseVoice + bản dịch Gemini 3.5 flash-lite (việc 06)."""
    rows = {}
    for lang in LANGS:
        path = os.path.join(testset, f"gemini-text-gemini-3.5-flash-lite-{lang}.tsv")
        items = []
        with open(path, encoding="utf-8-sig") as f:
            header = f.readline().rstrip("\n").split("\t")
            gi, vi = header.index("goc"), header.index("viet")
            for line in f:
                p = line.rstrip("\n").split("\t")
                if len(p) > max(gi, vi) and p[gi].strip():
                    items.append((p[gi].strip(), p[vi].strip()))
        rows[lang] = items
    return rows


def rss_mb():
    return psutil.Process().memory_info().rss / 1e6


def folder_mb(path):
    total = 0
    for root, _, files in os.walk(path):
        total += sum(os.path.getsize(os.path.join(root, f)) for f in files)
    return total / 1e6


class Marian:
    """Opus-MT (MarianMT) đã chuyển sang CTranslate2."""

    def __init__(self, path):
        self.path = path
        self.tr = ctranslate2.Translator(path, device="cpu", inter_threads=1, intra_threads=THREADS, compute_type="int8")
        self.src = spm.SentencePieceProcessor(model_file=os.path.join(path, "source.spm"))
        self.tgt = spm.SentencePieceProcessor(model_file=os.path.join(path, "target.spm"))

    def __call__(self, text):
        tokens = self.src.encode(text, out_type=str) + ["</s>"]
        out = self.tr.translate_batch([tokens], beam_size=1, max_decoding_length=128)
        return self.tgt.decode([t for t in out[0].hypotheses[0] if t != "</s>"])


class M2M:
    def __init__(self, path):
        self.path = path
        self.tr = ctranslate2.Translator(path, device="cpu", inter_threads=1, intra_threads=THREADS, compute_type="int8")
        self.sp = spm.SentencePieceProcessor(model_file=os.path.join(path, "sentencepiece.bpe.model"))

    def make(self, lang):
        def run(text):
            tokens = [f"__{M2M_CODES[lang]}__"] + self.sp.encode(text, out_type=str) + ["</s>"]
            out = self.tr.translate_batch([tokens], target_prefix=[["__vi__"]], beam_size=1, max_decoding_length=128)
            hyp = [t for t in out[0].hypotheses[0] if t not in ("__vi__", "</s>")]
            return self.sp.decode(hyp)
        return run


class NLLB:
    """NLLB-200 distilled 600M (CC-BY-NC — chỉ dùng cá nhân, ghi công Meta)."""

    def __init__(self, path):
        self.path = path
        self.tr = ctranslate2.Translator(path, device="cpu", inter_threads=1, intra_threads=THREADS, compute_type="int8")
        self.sp = spm.SentencePieceProcessor(model_file=os.path.join(path, "sentencepiece.bpe.model"))

    def make(self, lang):
        src_code = NLLB_CODES[lang]

        def run(text):
            tokens = [src_code] + self.sp.encode(text, out_type=str) + ["</s>"]
            out = self.tr.translate_batch([tokens], target_prefix=[[NLLB_TGT]], beam_size=1, max_decoding_length=128)
            hyp = [t for t in out[0].hypotheses[0] if t not in (NLLB_TGT, "</s>")]
            return self.sp.decode(hyp)
        return run


class Qwen:
    """Qwen3 nhỏ (Generator của CTranslate2), lệnh dịch ngắn, không "suy nghĩ"."""

    def __init__(self, path):
        from transformers import AutoTokenizer
        self.path = path
        self.gen = ctranslate2.Generator(path, device="cpu", inter_threads=1, intra_threads=THREADS, compute_type="int8")
        self.tok = AutoTokenizer.from_pretrained(path)

    def make(self, lang):
        names = {"en": "English", "ja": "Japanese", "ko": "Korean", "zh": "Chinese"}

        def run(text):
            msgs = [{"role": "user", "content": f"Translate this {names[lang]} subtitle line into natural Vietnamese. Output only the translation.\n{text}"}]
            prompt = self.tok.apply_chat_template(msgs, tokenize=False, add_generation_prompt=True, enable_thinking=False)
            ids = self.tok.convert_ids_to_tokens(self.tok.encode(prompt))
            out = self.gen.generate_batch([ids], max_length=96, sampling_topk=1, include_prompt_in_result=False,
                                          end_token=["<|im_end|>", "<|endoftext|>"])
            return self.tok.decode(out[0].sequences_ids[0], skip_special_tokens=True).strip()
        return run


def candidates(models):
    """Ứng viên → (cách nạp, hàm dịch theo tiếng, thư mục model để tính dung lượng)."""
    def opus():
        en_vi = Marian(os.path.join(models, "opus-mt-en-vi"))
        ja_vi = Marian(os.path.join(models, "opus-mt-ja-vi"))
        zh_vi = Marian(os.path.join(models, "opus-mt-zh-vi"))
        ko_en = Marian(os.path.join(models, "opus-mt-ko-en"))
        fns = {"en": en_vi, "ja": ja_vi, "zh": zh_vi, "ko": lambda t: en_vi(ko_en(t))}  # tiếng Hàn: vòng qua tiếng Anh
        return fns, [m.path for m in (en_vi, ja_vi, zh_vi, ko_en)]

    def opus_pivot():
        en_vi = Marian(os.path.join(models, "opus-mt-en-vi"))
        x_en = {l: Marian(os.path.join(models, f"opus-mt-{l}-en")) for l in ("ja", "ko", "zh")}
        fns = {"en": en_vi}
        for l, m in x_en.items():
            fns[l] = (lambda mm: (lambda t: en_vi(mm(t))))(m)
        return fns, [en_vi.path] + [m.path for m in x_en.values()]

    def m2m():
        m = M2M(os.path.join(models, "m2m100-418m"))
        return {l: m.make(l) for l in LANGS}, [m.path]

    def nllb():
        m = NLLB(os.path.join(models, "nllb-200-600m"))
        return {l: m.make(l) for l in LANGS}, [m.path]

    def qwen():
        q = Qwen(os.path.join(models, "qwen3-0.6b"))
        return {l: q.make(l) for l in LANGS}, [q.path]

    return {"opus-mt": opus, "opus-mt-qua-tieng-anh": opus_pivot, "m2m100-418m": m2m, "nllb-200-600m": nllb, "qwen3-0.6b": qwen}


def main():
    models, testset, out_path = sys.argv[1:4]
    wanted = sys.argv[4:] or ["opus-mt", "opus-mt-qua-tieng-anh", "m2m100-418m", "qwen3-0.6b"]
    b3 = load_b3(testset)
    all_c = candidates(models)
    with open(out_path, "w", encoding="utf-8") as out:
        out.write("ung_vien\tngon_ngu\tstt\tms\tgoc\tgemini\tmay\n")
        summary = []
        for name in wanted:
            base = rss_mb()
            t0 = time.perf_counter()
            try:
                fns, paths = all_c[name]()
            except Exception as ex:  # thiếu model / lỗi chuyển đổi: ghi lại, đo ứng viên khác
                summary.append(f"{name}\tLOI NAP: {type(ex).__name__}: {ex}")
                continue
            load_s = time.perf_counter() - t0
            size = sum(folder_mb(p) for p in paths)
            try:
                fns["en"]("Hello.")  # khởi động
            except Exception as ex:
                summary.append(f"{name}\tLOI KHOI DONG: {type(ex).__name__}: {ex}")
                continue
            per_lang = {}
            peak = rss_mb()
            for lang in LANGS:
                times = []
                for i, (src, gem) in enumerate(b3[lang]):
                    t = time.perf_counter()
                    try:
                        vi = fns[lang](src)
                    except Exception as ex:
                        vi = f"[LOI {type(ex).__name__}]"
                    ms = (time.perf_counter() - t) * 1000
                    times.append(ms)
                    peak = max(peak, rss_mb())
                    out.write(f"{name}\t{lang}\t{i}\t{ms:.0f}\t{src}\t{gem}\t{vi}\n")
                    out.flush()
                per_lang[lang] = times
            allt = [x for v in per_lang.values() for x in v]
            parts = " ".join(f"{l}:{statistics.median(v):.0f}/{max(v):.0f}" for l, v in per_lang.items())
            summary.append(f"{name}\tnap {load_s:.1f} s\tdung luong {size:.0f} MB\tRAM them {peak - base:.0f} MB"
                           f"\tdich trung vi {statistics.median(allt):.0f} ms, cham nhat {max(allt):.0f} ms\t{parts}")
            del fns
        out.write("\n# TONG KET\n" + "\n".join("# " + s for s in summary) + "\n")
    print("\n".join(summary))


if __name__ == "__main__":
    main()
