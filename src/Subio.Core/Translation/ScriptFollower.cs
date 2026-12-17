namespace Subio.Core.Translation;

/// <summary>Kết quả khi một câu chốt về.</summary>
/// <param name="Vietnamese">Bản dịch lấy từ kịch bản (null = không có, dịch như thường).</param>
/// <param name="HideGuess">Câu đoán đang hiện cho đoạn này là sai: ẩn ngay.</param>
/// <param name="GuessRight">Câu đoán đã hiện từ lúc bắt đầu nói là đúng.</param>
public readonly record struct ScriptFinal(string? Vietnamese, bool HideGuess, bool GuessRight);

/// <summary>
/// Việc 13: xem lại video thì phụ đề hiện đúng lúc giọng nói ("đi theo kịch bản").
/// <list type="bullet">
/// <item><b>Kịch bản</b> = chuỗi câu đã lưu của video theo thứ tự (lần xem trước), mỗi câu có bản dịch.</item>
/// <item><b>Dò vị trí:</b> câu chốt khớp với một câu trong kịch bản (giống ≥ 90%, hoặc nằm gọn trong câu đã lưu).
/// Khớp 2 câu liền nhau (hoặc 1 câu dài ≥ <see cref="LongKey"/> ký tự) thì "chắc chắn" đang ở đó.</item>
/// <item><b>Hiện sớm:</b> đã chắc chắn vị trí thì vừa có tiếng người nói (VAD) là trả câu tiếng Việt kế tiếp
/// (<see cref="OnSpeechStart"/>). Chữ tạm / chữ chốt về: khớp thì giữ, không khớp (tua, bỏ đoạn) thì ẩn ngay và dò lại.
/// Đoán sai 2 lần liền → thôi đoán tới khi dò lại chắc chắn.</item>
/// <item><b>Câu mới</b> (đoạn lần trước chưa xem): dịch như thường rồi chèn vào đúng chỗ trong kịch bản (<see cref="OnTranslated"/>).</item>
/// </list>
/// Gọi từ một luồng (luồng giao diện).
/// </summary>
public sealed class ScriptFollower
{
    public const double FinalMatch = 0.8;     // gần vị trí đang theo: chấp nhận lệch hơn (cắt đoạn khác lần trước)
    public const double FarMatch = SubtitleMemory.MinSimilarity;
    public const double PartialMaxError = 0.3;
    public const int MinPartialKey = 6;
    public const int LongKey = 20;
    public const int Lookahead = 3;
    public const int MaxWrong = 2;

    private sealed record Line(string Key, string Vietnamese);

    private readonly List<Line> _script;
    private int _pos = -1;          // câu cuối cùng đã khớp
    private bool _locked;           // chắc chắn vị trí
    private int _wrong;             // số lần đoán sai liền
    private int _lastFarMatch = -10;
    private int _newInARow;         // số câu mới (không có trong kịch bản) liền nhau
    private (int Segment, int Line)? _guess;
    private readonly Dictionary<int, string> _pendingNew = new(); // đoạn → key của câu mới, chờ bản dịch

    public ScriptFollower(IEnumerable<(string Original, string Vietnamese)> script)
    {
        _script = new List<Line>();
        var seen = new HashSet<string>();
        foreach (var (o, v) in script)
        {
            string key = SubtitleMemory.Normalize(o);
            if (key.Length == 0 || string.IsNullOrWhiteSpace(v) || !seen.Add(key)) continue; // lần xem sau ghi lại câu cũ: bỏ trùng
            _script.Add(new Line(key, v.Trim()));
        }
    }

    public int Count => _script.Count;

    /// <summary>Đang chắc chắn vị trí và còn được đoán.</summary>
    public bool Following => _locked && _wrong < MaxWrong;

    /// <summary>
    /// Vừa có tiếng người nói cho đoạn <paramref name="segment"/>: câu tiếng Việt kế tiếp, nếu đoán được.
    /// Đo lần đầu (việc 13): đoán ngay lúc bắt đầu nói sai quá nhiều (tiếng Anh 30 sai / 5 đúng trong 4 phút) vì lần này
    /// hay cắt câu khác lần trước. App giờ <b>không hiện</b> câu đoán ở bước này mà chờ chữ tạm đầu tiên
    /// (<see cref="OnPartial"/>); hàm giữ lại để test / đo.
    /// </summary>
    public string? OnSpeechStart(int segment)
    {
        if (!Following || _guess?.Segment == segment) return _guess?.Segment == segment ? _script[_guess.Value.Line].Vietnamese : null;
        int next = _pos + 1;
        if (next >= _script.Count) return null;
        _guess = (segment, next);
        return _script[next].Vietnamese;
    }

    /// <summary>
    /// Chữ tạm của đoạn đang nói. Đang theo kịch bản và chữ tạm khớp <b>đầu</b> một trong 2 câu kế tiếp → trả câu tiếng Việt
    /// đó để hiện ngay (chưa chờ chốt câu). Không khớp → null (không hiện gì, chờ chốt câu như thường).
    /// Đã hiện một câu cho đoạn này mà chữ tạm sau không còn khớp → trả <see cref="Withdraw"/> (ẩn ngay).
    /// </summary>
    public string? OnPartial(int segment, string text)
    {
        string key = SubtitleMemory.Normalize(text);
        if (key.Length < MinPartialKey) return null;
        if (_guess is { } g && g.Segment == segment)
        {
            if (HeadMatches(key, _script[g.Line].Key)) return null; // vẫn khớp: giữ câu đang hiện
            _guess = null;
            MarkWrong();
            return Withdraw;
        }
        if (!Following) return null;
        for (int j = _pos + 1; j <= Math.Min(_script.Count - 1, _pos + 2); j++)
        {
            if (!HeadMatches(key, _script[j].Key)) continue;
            _guess = (segment, j);
            return _script[j].Vietnamese;
        }
        return null;
    }

    /// <summary>Giá trị <see cref="OnPartial"/> trả khi câu đã hiện cho đoạn này là sai: ẩn ngay.</summary>
    public const string Withdraw = "\u0000";

    /// <summary>Chữ tạm là phần đầu câu đang nói: so với cùng độ dài đầu câu đã lưu (cho lệch vài chữ).</summary>
    private static bool HeadMatches(string key, string want)
    {
        string head = want.Length > key.Length ? want[..Math.Min(want.Length, key.Length + 3)] : want;
        return (double)SubtitleMemory.SubstringDistance(key, head) / key.Length <= PartialMaxError;
    }

    /// <summary>Câu chốt của đoạn <paramref name="segment"/>.</summary>
    public ScriptFinal OnFinal(int segment, string text)
    {
        string key = SubtitleMemory.Normalize(text);
        var guess = _guess is { } g && g.Segment == segment ? g : ((int Segment, int Line)?)null;
        if (guess is not null) _guess = null;
        if (key.Length == 0) return new ScriptFinal(null, guess is not null, false);

        // 1) Gần vị trí đã khớp (kể cả khi tạm thôi đoán): khớp ở đây là chắc chắn lại vị trí.
        if (_pos >= 0)
        {
            for (int j = _pos + 1; j <= Math.Min(_script.Count - 1, _pos + Lookahead); j++)
            {
                // Câu đơn trước; không khớp thì thử: lần này nghe 2 câu liền nhau của kịch bản thành 1
                // ("As well." + "So." → "As well so.") – so cả câu, không tính kiểu "nằm gọn trong".
                bool single = Matches(key, _script[j].Key, FinalMatch);
                bool joined = !single && j + 1 < _script.Count && WholeMatch(key, _script[j].Key + _script[j + 1].Key, FinalMatch);
                if (!single && !joined) continue;
                int last = joined ? j + 1 : j;
                string vi = joined ? _script[j].Vietnamese + " " + _script[j + 1].Vietnamese : _script[j].Vietnamese;
                bool right = guess is { } gg && gg.Line == j;
                _pos = last;
                _locked = true;
                _wrong = 0;
                _newInARow = 0;
                return new ScriptFinal(vi, guess is not null && !right, right);
            }
        }

        // 2) Cả kịch bản (khách tua / mới vào).
        int best = -1;
        double bestScore = 0;
        for (int j = 0; j < _script.Count; j++)
        {
            double s = Score(key, _script[j].Key);
            if (s >= FarMatch && s > bestScore) { bestScore = s; best = j; }
        }
        if (best >= 0)
        {
            if (guess is not null) MarkWrong(); // khớp một câu ở chỗ khác hẳn: khách đã tua
            _newInARow = 0;
            bool consecutive = (_lastFarMatch >= 0 && best == _lastFarMatch + 1) || (_pos >= 0 && best == _pos + 1);
            _lastFarMatch = best;
            _pos = best;
            if (consecutive || key.Length >= LongKey)
            {
                _wrong = 0; // dò lại chắc chắn: cho đoán tiếp
                _locked = true;
            }
            return new ScriptFinal(_script[best].Vietnamese, guess is not null, false);
        }

        // 3) Câu mới: dịch như thường, chèn vào sau vị trí hiện tại khi có bản dịch.
        //    Một câu mới chưa chắc là tua (lần trước có thể cắt mất câu này): chỉ thôi đoán khi gặp 2 câu mới liền nhau.
        _pendingNew[segment] = key;
        _newInARow++;
        if (_newInARow >= MaxWrong) { _locked = false; _wrong = MaxWrong; }
        return new ScriptFinal(null, guess is not null, false);
    }

    /// <summary>Bản dịch (API) của một câu mới về: chèn vào kịch bản ngay sau câu đang theo.</summary>
    public void OnTranslated(int segment, string vietnamese)
    {
        if (!_pendingNew.Remove(segment, out var key) || string.IsNullOrWhiteSpace(vietnamese)) return;
        int at = Math.Clamp(_pos + 1, 0, _script.Count);
        _script.Insert(at, new Line(key, vietnamese.Trim()));
        _pos = at;
    }

    private void MarkWrong()
    {
        _wrong++;
        if (_wrong >= MaxWrong) _locked = false;
    }

    /// <summary>Độ giống: cả câu (≥ ngưỡng) hoặc câu mới nằm gọn trong câu đã lưu / ngược lại (lần này cắt đoạn khác).</summary>
    internal static double Score(string key, string saved)
    {
        double whole = Math.Abs(key.Length - saved.Length) <= Math.Max(key.Length, saved.Length) * 0.35
            ? SubtitleMemory.Similarity(key, saved) : 0;
        double inside = 0;
        if (key.Length >= SubtitleMemory.MinContainedLength && saved.Length > key.Length && key.Length * 2 >= saved.Length)
            inside = 1.0 - (double)SubtitleMemory.SubstringDistance(key, saved) / key.Length;
        else if (saved.Length >= SubtitleMemory.MinContainedLength && key.Length > saved.Length && saved.Length * 2 >= key.Length)
            inside = 1.0 - (double)SubtitleMemory.SubstringDistance(saved, key) / saved.Length;
        return Math.Max(whole, inside);
    }

    private static bool WholeMatch(string key, string saved, double min) =>
        Math.Abs(key.Length - saved.Length) <= Math.Max(key.Length, saved.Length) * (1 - min)
        && SubtitleMemory.Similarity(key, saved) >= min;

    private static bool Matches(string key, string saved, double min) =>
        key.Length < 4 ? key == saved : Score(key, saved) >= min;
}
