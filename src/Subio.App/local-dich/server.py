# Subio 04B/GPT-6: server dich cuc bo (NLLB-200 qua CTranslate2), chay JSON-lines tren stdin/stdout.
# Subio goi:  {"texts": ["...", "..."], "src": "ja"}
# Server tra: {"translations": ["...", ...], "model": "nllb-200-600m", "ms": 123}
# Loi:        {"error": "..."}
# Model: %LOCALAPPDATA%\\Subio\\models\\dich-thu\\<model>\\model.bin (xem tools\\dich-tren-may\\chuan-bi.ps1).
# Chi doc/ghi qua stdin-stdout; KHONG in gi khac ra stdout (log ra stderr).
import json
import os
import sys
import time

MODEL = os.environ.get("SUBIO_LOCAL_MODEL", "nllb-200-600m")
MODELS = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Subio", "models", "dich-thu")
MPATH = os.path.join(MODELS, MODEL)

# Ma ngon ngu NLLB cho CTranslate2: KHONG gach duoi (xem bench.py — "__eng_Latn__" la dang tokenizer HF,
# sentencepiece khong chua -> token rac). "auto"/khong ro -> bao loi de Subio fallback.
SRC = {"en": "eng_Latn", "ja": "jpn_Jpan", "ko": "kor_Hang", "zh": "zho_Hans",
       "zho": "zho_Hans", "cmn": "zho_Hans"}
TGT = "vie_Latn"
MAX_LEN = 2000  # cau dai bat thuong: cat de khong treo


def log(*a):
    print(*a, file=sys.stderr, flush=True)


def main():
    if not os.path.exists(os.path.join(MPATH, "model.bin")):
        log("thieu model:", MPATH)
        sys.exit(3)
    import ctranslate2
    import sentencepiece as spm

    t0 = time.perf_counter()
    tr = ctranslate2.Translator(MPATH, device="cpu", inter_threads=1, intra_threads=4, compute_type="int8")
    sp = spm.SentencePieceProcessor(model_file=os.path.join(MPATH, "sentencepiece.bpe.model"))
    log(f"nap {MODEL} sau {time.perf_counter() - t0:.1f}s")

    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        try:
            req = json.loads(line)
            src = SRC.get(str(req.get("src", "")).lower())
            texts = [str(t)[:MAX_LEN] for t in req.get("texts", [])]
            if src is None:
                raise ValueError(f"ngon ngu nguon khong ro: {req.get('src')}")
            if not texts:
                raise ValueError("khong co cau nao")
            start = time.perf_counter()
            outs = []
            for text in texts:
                tokens = [src] + sp.encode(text, out_type=str) + ["</s>"]
                out = tr.translate_batch([tokens], target_prefix=[[TGT]], beam_size=1, max_decoding_length=128)
                hyp = [t for t in out[0].hypotheses[0] if t not in (TGT, "</s>")]
                outs.append(sp.decode(hyp).strip())
            ms = round((time.perf_counter() - start) * 1000)
            sys.stdout.write(json.dumps({"translations": outs, "model": MODEL, "ms": ms}, ensure_ascii=False) + "\n")
            sys.stdout.flush()
        except Exception as ex:  # bao loi cho tung request, server song tiep
            try:
                sys.stdout.write(json.dumps({"error": f"{type(ex).__name__}: {ex}"}, ensure_ascii=False) + "\n")
                sys.stdout.flush()
            except Exception:
                break


if __name__ == "__main__":
    main()
