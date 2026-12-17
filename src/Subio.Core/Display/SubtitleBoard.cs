using Subio.Core.Translation;

namespace Subio.Core.Display;

/// <summary>Kiểu chữ của một dòng phụ đề.</summary>
public enum LineStyle
{
    /// <summary>Chữ chính thức (trắng).</summary>
    Final,
    /// <summary>Chữ tạm / bản dịch sớm (nhạt).</summary>
    Draft,
    /// <summary>Câu trước (hơi nhạt).</summary>
    Previous,
    /// <summary>Chữ gốc nhỏ dưới bản dịch (chế độ Song ngữ).</summary>
    SmallOriginal,
}

/// <param name="Big">true = dòng chữ to (dòng chính).</param>
public readonly record struct BoardLine(string Text, LineStyle Style, bool Big, bool Italic = false)
{
    public static readonly BoardLine Empty = new("", LineStyle.Previous, false);
}

/// <summary>Hai dòng phụ đề cần vẽ. <see cref="RecheckAt"/>: lúc nên vẽ lại (hết thời gian giữ câu), null = không cần.</summary>
public readonly record struct BoardFrame(BoardLine Top, BoardLine Bottom, DateTime? RecheckAt);

/// <summary>
/// Việc 10b: quyết định khung phụ đề hiện chữ gì, không phụ thuộc WPF để test được.
/// <list type="bullet">
/// <item><b>Tiếng Việt:</b> chỉ hiện tiếng Việt. Câu đang nói chưa có bản dịch thì giữ nguyên câu tiếng Việt trước
/// (hoặc "…" nhạt nếu chưa có câu nào). Bản dịch sớm hiện nhạt trên cùng dòng, bản chốt thay bằng chữ trắng.</item>
/// <item><b>Song ngữ:</b> tiếng Việt to ở trên, chữ gốc của chính câu đó nhỏ ở dưới.</item>
/// <item><b>Tiếng gốc:</b> như cũ (câu trước ở trên, câu đang nói ở dưới, chữ tạm nghiêng nhạt).</item>
/// </list>
/// Câu tiếng Việt đã chốt được giữ ở dòng chính ít nhất <see cref="HoldFor"/> trước khi câu sau thay.
/// Gọi từ một luồng (luồng giao diện).
/// </summary>
public sealed class SubtitleBoard
{
    private sealed class Seg
    {
        public required int Index { get; init; }
        public string Original { get; set; } = "";
        public bool Partial { get; set; }
        public string? Vietnamese { get; set; }
        public string? Draft { get; set; }
        public bool Failed { get; set; }
        /// <summary>Đã gộp vào câu sau để dịch chung (việc 10b mục 4): không chờ bản dịch riêng.</summary>
        public bool Merged { get; set; }
        /// <summary>Lúc bản dịch chốt hiện lần đầu ở dòng chính.</summary>
        public DateTime? ShownAt { get; set; }
    }

    public const string Waiting = "…";
    public const string Listening = "Subio đang nghe…";
    public static readonly TimeSpan MinHold = TimeSpan.FromSeconds(1.5);
    public static readonly TimeSpan HoldPerChar = TimeSpan.FromMilliseconds(50);
    public static readonly TimeSpan MaxHold = TimeSpan.FromSeconds(4);
    private const int Keep = 8;

    private readonly List<Seg> _segs = new();
    private string _placeholder = Listening;

    /// <summary>Thời gian giữ một câu tiếng Việt đã chốt cho kịp đọc: ≥ 1,5 s, thêm 50 ms mỗi ký tự, tối đa 4 s.</summary>
    public static TimeSpan HoldFor(string vietnamese)
    {
        var t = TimeSpan.FromTicks(Math.Max(MinHold.Ticks, HoldPerChar.Ticks * vietnamese.Length));
        return t > MaxHold ? MaxHold : t;
    }

    public void Reset(string placeholder = Listening)
    {
        _segs.Clear();
        _placeholder = placeholder;
    }

    private Seg Get(int index)
    {
        var s = _segs.FirstOrDefault(x => x.Index == index);
        if (s is not null) return s;
        s = new Seg { Index = index };
        int at = _segs.FindIndex(x => x.Index > index);
        if (at < 0) _segs.Add(s); else _segs.Insert(at, s);
        while (_segs.Count > Keep) _segs.RemoveAt(0);
        return s;
    }

    private Seg? Find(int index) => _segs.FirstOrDefault(x => x.Index == index);

    /// <summary>Chữ tạm của câu đang nói. Bỏ qua nếu câu đã chốt.</summary>
    public void SetPartial(int index, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (_segs.Count > 0 && index < _segs[0].Index) return;
        var s = Get(index);
        if (!s.Partial && s.Original.Length > 0) return;
        s.Original = text;
        s.Partial = true;
    }

    /// <summary>Chữ chốt. Rỗng = đoạn không có chữ (ví dụ chữ bịa đã lọc): bỏ đoạn đó.</summary>
    public void SetFinal(int index, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            if (Find(index) is { } gone) _segs.Remove(gone);
            return;
        }
        var s = Get(index);
        s.Original = text;
        s.Partial = false;
    }

    /// <summary>Bản dịch sớm (từ chữ tạm). Bỏ nếu câu đã có bản chốt.</summary>
    public void SetDraft(int index, string vietnamese)
    {
        if (Find(index) is not { } s || s.Vietnamese is not null || string.IsNullOrWhiteSpace(vietnamese)) return;
        s.Draft = vietnamese.Trim();
    }

    /// <summary>Bản dịch chốt. null = dịch lỗi.</summary>
    public void SetTranslation(int index, string? vietnamese)
    {
        if (Find(index) is not { } s) return;
        if (string.IsNullOrWhiteSpace(vietnamese)) { s.Failed = true; return; }
        s.Vietnamese = vietnamese.Trim();
        s.Failed = false;
    }

    /// <summary>Việc 13: câu tiếng Việt đoán trước từ kịch bản, hiện ngay khi người bắt đầu nói (đoạn chưa có chữ).</summary>
    public void SetGuess(int index, string vietnamese)
    {
        if (string.IsNullOrWhiteSpace(vietnamese) || (_segs.Count > 0 && index < _segs[0].Index)) return;
        var s = Get(index);
        if (s.Vietnamese is not null) return;
        s.Vietnamese = vietnamese.Trim();
    }

    /// <summary>Việc 13: câu đoán sai (khách tua / đoạn khác) – bỏ bản dịch đang hiện của đoạn này.</summary>
    public void ClearTranslation(int index)
    {
        if (Find(index) is not { } s) return;
        s.Vietnamese = null;
        s.Draft = null;
        s.ShownAt = null;
    }

    /// <summary>Câu <paramref name="index"/> được gộp vào câu sau để dịch chung: không chờ bản dịch riêng của nó.</summary>
    public void SetMerged(int index)
    {
        if (Find(index) is { } s) s.Merged = true;
    }

    /// <summary>Câu cuối của nhóm đã gộp: chữ gốc hiện ở chế độ Song ngữ là cả câu đã ghép (khớp với bản dịch).</summary>
    public void SetJoinedOriginal(int index, string joined)
    {
        if (Find(index) is { Partial: false } s && !string.IsNullOrWhiteSpace(joined)) s.Original = joined;
    }

    /// <summary>Có bản dịch (sớm hoặc chốt) của câu này chưa (để đo lúc tiếng Việt hiện lần đầu).</summary>
    public bool HasVietnamese(int index) => Find(index) is { } s && (s.Vietnamese ?? s.Draft) is not null;

    public BoardFrame Compose(SubtitleMode mode, bool translationEnabled, DateTime now)
    {
        if (_segs.Count == 0) return new BoardFrame(BoardLine.Empty, new BoardLine(_placeholder, LineStyle.Final, true), null);
        if (!translationEnabled || mode == SubtitleMode.Original) return ComposeOriginal();

        var (shown, before, recheck) = PickShown(now);
        if (mode == SubtitleMode.Bilingual) return ComposeBilingual(shown, recheck);

        // Tiếng Việt: dòng trên = câu tiếng Việt trước, dòng chính = câu đang hiện.
        // Founder 30/11: chế độ Tiếng Việt KHÔNG tự hiện chữ gốc (tiếng Nhật) thay bản dịch —
        // câu dịch lỗi / chưa có bản dịch thì hiện "…" nhạt, giữ câu tiếng Việt trước đó.
        var top = before is null || (before.Vietnamese is null && before.Draft is null)
            ? BoardLine.Empty
            : new BoardLine(TextOf(before)!, LineStyle.Previous, false);
        if (shown is null || (shown.Vietnamese is null && shown.Draft is null))
            return new BoardFrame(top, new BoardLine(Waiting, LineStyle.Draft, true), recheck);
        return new BoardFrame(top, LineOf(shown, big: true), recheck);
    }

    private BoardFrame ComposeOriginal()
    {
        var cur = _segs[^1];
        var prev = _segs.Count > 1 ? _segs[^2] : null;
        var top = prev is null ? BoardLine.Empty : new BoardLine(prev.Original, LineStyle.Previous, false);
        var bottom = new BoardLine(cur.Original, cur.Partial ? LineStyle.Draft : LineStyle.Final, true, cur.Partial);
        return new BoardFrame(top, bottom, null);
    }

    private BoardFrame ComposeBilingual(Seg? shown, DateTime? recheck)
    {
        if (shown is null)
        {
            var cur = _segs[^1];
            return new BoardFrame(new BoardLine(Waiting, LineStyle.Draft, true),
                new BoardLine(cur.Original, LineStyle.SmallOriginal, false, cur.Partial), recheck);
        }
        return new BoardFrame(LineOf(shown, big: true),
            new BoardLine(shown.Original, LineStyle.SmallOriginal, false, shown.Partial), recheck);
    }

    /// <summary>Chữ tiếng Việt để hiện của một câu: bản chốt, bản sớm, hoặc chữ gốc nếu dịch lỗi (không còn gì khác).</summary>
    private static string? TextOf(Seg s) => s.Vietnamese ?? s.Draft ?? (s.Failed && !s.Partial ? s.Original : null);

    private static BoardLine LineOf(Seg s, bool big) =>
        s.Vietnamese is { } v ? new BoardLine(v, LineStyle.Final, big)
        : s.Draft is { } d ? new BoardLine(d, LineStyle.Draft, big)
        : new BoardLine(s.Original, LineStyle.Final, big); // dịch lỗi: hiện chữ gốc, không nghiêng

    /// <summary>
    /// Câu đang hiện ở dòng chính: câu mới nhất có chữ tiếng Việt, trừ khi câu chốt trước nó chưa hiện đủ lâu.
    /// Trả kèm câu tiếng Việt trước đó (dòng trên) và lúc cần vẽ lại.
    /// </summary>
    private (Seg? Shown, Seg? Before, DateTime? Recheck) PickShown(DateTime now)
    {
        Seg? shown = null, before = null;
        DateTime? recheck = null;
        foreach (var s in _segs)
        {
            if (s.Merged || TextOf(s) is null) continue;
            if (shown is { Vietnamese: not null, ShownAt: { } at })
            {
                var until = at + HoldFor(shown.Vietnamese);
                if (now < until) { recheck = until; break; }
            }
            if (shown is not null && TextOf(shown) is not null && shown.Vietnamese is not null) before = shown;
            shown = s;
        }
        if (shown is { Vietnamese: not null, ShownAt: null }) shown.ShownAt = now;
        return (shown, before, recheck);
    }
}
