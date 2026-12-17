using System.Text.RegularExpressions;

namespace Subio.Core.Translation;

/// <summary>Bản dịch sớm (từ chữ tạm) của một câu đang nói.</summary>
public sealed class DraftEventArgs : EventArgs
{
    public required int SegmentIndex { get; init; }
    public required string Vietnamese { get; init; }
    public BatchTranslationResult? Api { get; init; }
    public int Generation { get; init; }
}

/// <summary>
/// Việc 10b mục 2: dịch sớm. Câu đang nói đã dài ≥ <see cref="MinSpeechMs"/> (hoặc có thêm ≥ <see cref="MinNewWords"/> từ
/// so với lần dịch sớm trước) thì gửi chữ tạm đi dịch, để tiếng Việt hiện trước khi người nói dứt câu.
/// Mỗi câu tối đa <see cref="MaxDraftsPerSegment"/> lần; chỉ 1 lần gọi cùng lúc (đang gọi thì bỏ lượt này);
/// câu đã chốt thì hủy lần dịch sớm còn treo và bỏ kết quả về muộn. Không lưu bản dịch sớm vào bộ nhớ phụ đề.
/// Nhiệm vụ 04B: đi qua <see cref="TranslationRateLimiter"/> chung với hàng dịch (không vượt giới hạn request),
/// và ghi bản dịch sớm vào <see cref="DraftReuseStore"/> để câu chốt giống hệt thì tái dùng, không gọi API lần nữa.
/// </summary>
public sealed class EarlyTranslator : IDisposable
{
    public const double MinSpeechMs = 1500;
    public const int MinNewWords = 4;

    /// <summary>Mặc định 1 (nhiệm vụ 04B): tối đa 1 dịch sớm + 1 bản chốt = 2 request/câu, trước đây là 3.</summary>
    public const int MaxDraftsPerSegment = 1;

    private readonly ITranslator _translator;
    private SubtitleMemory? _memory;
    private readonly TranslationRateLimiter? _rateLimiter;
    private readonly DraftReuseStore? _draftStore;
    private readonly object _lock = new();
    private readonly CancellationTokenSource _cts = new();
    private int _segment = -1;
    private int _drafts;
    private int _lastWords;
    private int _finalized = -1;
    private int _generation;
    private CancellationTokenSource? _inFlight;
    private readonly Queue<string> _context = new();

    public int Generation { get { lock (_lock) return _generation; } set { lock (_lock) _generation = value; } }

    /// <summary>Việc 16 (lỗi 3): hủy lần dịch sớm đang treo và xóa ngữ cảnh cũ khi tua / đổi video.</summary>
    public void Reset(int newGeneration)
    {
        lock (_lock)
        {
            _generation = newGeneration;
            _segment = -1;
            _drafts = 0;
            _lastWords = 0;
            _finalized = -1;
            _context.Clear();
            _inFlight?.Cancel();
        }
    }

    public void SetMemory(SubtitleMemory? memory) => Volatile.Write(ref _memory, memory);

    public EarlyTranslator(ITranslator translator, SubtitleMemory? memory,
        TranslationRateLimiter? rateLimiter = null, DraftReuseStore? drafts = null)
    {
        _translator = translator;
        _memory = memory;
        _rateLimiter = rateLimiter;
        _draftStore = drafts;
    }

    public event EventHandler<DraftEventArgs>? DraftReady;

    /// <summary>Số lần gọi API dịch sớm (để đo chi phí).</summary>
    public int Calls { get; private set; }

    /// <summary>Đếm "từ": chữ Latinh / Hàn theo khoảng trắng; chữ Trung / Nhật mỗi 2 ký tự tính 1 từ.</summary>
    public static int WordCount(string text)
    {
        int cjk = Regex.Matches(text, @"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}]").Count;
        int words = Regex.Matches(Regex.Replace(text, @"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}]", " "), @"[\p{L}\p{N}]+").Count;
        return words + (cjk + 1) / 2;
    }

    /// <summary>Có nên dịch sớm chữ tạm này không (logic thuần, để test).</summary>
    public static bool ShouldDraft(double speechMs, int words, int draftsSoFar, int wordsAtLastDraft) =>
        draftsSoFar < MaxDraftsPerSegment
        && words >= 2
        && (draftsSoFar == 0 ? speechMs >= MinSpeechMs || words >= MinNewWords : words - wordsAtLastDraft >= MinNewWords);

    /// <summary>Chữ tạm mới của câu <paramref name="index"/>. Gọi từ một luồng.</summary>
    public void OnPartial(int index, string text, double speechMs, string language)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        CancellationTokenSource call;
        IReadOnlyList<string> context;
        int gen;
        lock (_lock)
        {
            if (index <= _finalized) return;
            if (index != _segment) { _segment = index; _drafts = 0; _lastWords = 0; }
            int words = WordCount(text);
            if (!ShouldDraft(speechMs, words, _drafts, _lastWords)) return;
            if (_inFlight is not null) return; // đang gọi: bỏ lượt này, không dồn
            if (Volatile.Read(ref _memory)?.Lookup(text) is not null) return; // câu đã lưu: bản chốt sẽ tới gần như ngay
            _drafts++;
            _lastWords = words;
            gen = _generation;
            call = _inFlight = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            context = _context.ToArray();
        }
        _ = RunAsync(index, text, language, context, gen, call);
    }

    /// <summary>Câu đã chốt (gọi trước khi gửi dịch chốt): hủy dịch sớm còn treo, bỏ kết quả về sau.</summary>
    public void OnFinal(int index, string text)
    {
        lock (_lock)
        {
            _finalized = Math.Max(_finalized, index);
            if (_segment <= index) _inFlight?.Cancel();
            if (!string.IsNullOrWhiteSpace(text))
            {
                _context.Enqueue(text);
                while (_context.Count > TranslationQueue.ContextSize) _context.Dequeue();
            }
        }
    }

    private async Task RunAsync(int index, string text, string language, IReadOnlyList<string> context, int gen, CancellationTokenSource call)
    {
        try
        {
            BatchTranslationResult r;
            if (_rateLimiter is not null)
            {
                using var lease = await _rateLimiter.AcquireAsync(call.Token);
                r = await _translator.TranslateBatchAsync(new BatchTranslationRequest([text], context, language), call.Token);
            }
            else
            {
                r = await _translator.TranslateBatchAsync(new BatchTranslationRequest([text], context, language), call.Token);
            }
            lock (_lock) Calls++;
            string vi = r.Texts.Count > 0 ? r.Texts[0] : "";
            bool stale;
            lock (_lock) stale = gen != _generation || index <= _finalized;
            if (!stale && !string.IsNullOrWhiteSpace(vi))
            {
                _draftStore?.Store(text, vi, context);
                DraftReady?.Invoke(this, new DraftEventArgs { SegmentIndex = index, Vietnamese = vi, Api = r, Generation = gen });
            }
        }
        catch (Exception)
        {
            // Bản dịch sớm lỗi / bị hủy: bỏ qua, bản chốt vẫn đi đường cũ (và báo lỗi nếu có).
        }
        finally
        {
            lock (_lock) { if (ReferenceEquals(_inFlight, call)) _inFlight = null; }
            call.Dispose();
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
