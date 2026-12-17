using System.Diagnostics;
using System.Windows.Threading;
using Subio.Core.Diagnostics;
using Subio.Core.Pipeline;
using Subio.Core.Translation;

namespace Subio.App;

/// <summary>
/// Việc 13: xem lại video thì tiếng Việt hiện đúng lúc người nói ("đi theo kịch bản").
/// Logic dò vị trí / đoán / đoán sai nằm ở <see cref="ScriptFollower"/> (Subio.Core, có test).
/// Ở đây chỉ nối: VAD báo bắt đầu nói → hiện câu kế tiếp; chữ tạm / chữ chốt → xác nhận hoặc ẩn; ghi log "kichban".
/// </summary>
public partial class MainWindow
{
    private ScriptFollower? _script;
    private readonly object _scriptLock = new();
    private readonly Dictionary<int, long> _speechStart = new();   // đoạn → lúc bắt đầu nói (Stopwatch)
    private readonly Dictionary<int, long> _guessShownAt = new();  // đoạn → lúc hiện câu đoán

    private void StartScript(SubtitleMemory memory, TranscriptionPipeline pipeline)
    {
        lock (_scriptLock)
        {
            _speechStart.Clear();
            _guessShownAt.Clear();
            _script = _settings.ScriptFollow ? new ScriptFollower(memory.Script()) : null;
        }
        if (_script is not null) pipeline.SpeechStarted += OnSpeechStarted;
    }

    /// <summary>Luồng VAD: người vừa bắt đầu nói đoạn mới (chỉ ghi lại lúc bắt đầu để đo).</summary>
    private void OnSpeechStarted(object? sender, SpeechStartedEventArgs e)
    {
        lock (_scriptLock)
        {
            if (_script is null) return;
            _speechStart[e.SegmentIndex] = e.Timestamp;
        }
    }

    /// <summary>
    /// Luồng nhận dạng: chữ tạm. Khớp đầu câu kế tiếp trong kịch bản → hiện ngay câu tiếng Việt đã lưu.
    /// true = đoạn này đang có câu từ kịch bản (không cần dịch sớm).
    /// </summary>
    private bool ScriptPartial(int index, string text)
    {
        string? vi;
        lock (_scriptLock)
        {
            if (_script is null) return false;
            vi = _script.OnPartial(index, text);
            if (vi is null) return _guessShownAt.ContainsKey(index);
            if (vi == ScriptFollower.Withdraw) _guessShownAt.Remove(index);
            else _guessShownAt[index] = Stopwatch.GetTimestamp();
        }
        if (vi == ScriptFollower.Withdraw)
        {
            Dispatcher.BeginInvoke(() =>
            {
                _subtitle?.ClearTranslation(index);
                _logger?.RecordScript(index, "doan-sai", -1);
            });
            return false;
        }
        Dispatcher.BeginInvoke(() =>
        {
            _subtitle?.ShowGuess(index, vi);
            NoteFirstVietnamese(index);
        });
        return true;
    }

    /// <summary>Luồng nhận dạng: chữ chốt. true = đã có bản dịch từ kịch bản (không gửi đi dịch).</summary>
    private bool ScriptFinal(int index, string text)
    {
        ScriptFinal r;
        long start, shown;
        lock (_scriptLock)
        {
            if (_script is null) return false;
            r = _script.OnFinal(index, text);
            start = _speechStart.TryGetValue(index, out var s) ? s : 0;
            shown = _guessShownAt.TryGetValue(index, out var g) ? g : 0;
            _guessShownAt.Remove(index);
            foreach (int old in _speechStart.Keys.Where(k => k < index - 20).ToList()) _speechStart.Remove(old);
        }
        if (r.HideGuess)
            Dispatcher.BeginInvoke(() =>
            {
                _subtitle?.ClearTranslation(index);
                _logger?.RecordScript(index, "doan-sai", -1);
            });
        if (r.Vietnamese is not { } vi) return false;

        long now = Stopwatch.GetTimestamp();
        Dispatcher.BeginInvoke(() =>
        {
            _subtitle?.ShowTranslation(index, vi);
            double ms = start == 0 ? -1 : LatencyStats.ElapsedMs(start, r.GuessRight && shown != 0 ? shown : now);
            _logger?.RecordScript(index, r.GuessRight ? "doan-dung" : "khop-sau", ms);
            _logger?.RecordTranslation(0, null, 0, 0, 0m, fromMemory: true, model: null, error: null, vietnamese: vi);
            RecordShown(index, fromMemory: true);
        }, DispatcherPriority.Background);
        return true;
    }

    /// <summary>Luồng giao diện: bản dịch (API / bộ nhớ) của câu chưa có trong kịch bản → chèn vào kịch bản.</summary>
    private void ScriptTranslated(int index, string vietnamese, bool fromMemory)
    {
        lock (_scriptLock)
        {
            if (_script is null) return;
            _script.OnTranslated(index, vietnamese);
        }
        _logger?.RecordScript(index, fromMemory ? "bo-nho" : "moi", -1);
    }
}
