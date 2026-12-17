using Subio.Core.Display;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Việc 13: xem lại video – dò vị trí, hiện sớm, đoán sai, tua, chèn câu mới.</summary>
public class Viec13Tests
{
    private static readonly (string, string)[] Lines =
    [
        ("And to practice your listening comprehension.", "Và để luyện nghe hiểu."),
        ("I'm going to film a video about how I do.", "Tôi sẽ quay một video về cách tôi làm."),
        ("My makeup and I need to do my hair.", "Trang điểm và tôi cần làm tóc."),
        ("Start with my hair because this is literally.", "Bắt đầu với tóc vì đây thực sự là"),
        ("So I have a fringe that's this hair at the front here.", "Tôi có phần tóc mái ở phía trước."),
        ("Normally I use straighteners.", "Bình thường tôi dùng máy duỗi."),
        ("While I wait, today I have a day off.", "Trong lúc chờ, hôm nay tôi được nghỉ."),
        ("I really enjoy writing so when I have a day off.", "Tôi rất thích viết nên khi được nghỉ."),
    ];

    private static ScriptFollower Follower() => new(Lines);

    [Fact]
    public void LocksAfterTwoConsecutiveMatches_ThenGuessesNextAtSpeechStart()
    {
        var f = Follower();
        Assert.Null(f.OnSpeechStart(0));                       // chưa biết đang ở đâu
        Assert.Equal("Và để luyện nghe hiểu.", f.OnFinal(0, "And to practice your listening comprehension.").Vietnamese);
        Assert.True(f.Following);                              // câu dài ≥ 20 ký tự: đủ chắc
        Assert.Equal("Tôi sẽ quay một video về cách tôi làm.", f.OnSpeechStart(1));
        var r = f.OnFinal(1, "I'm going to film a video about how I do");
        Assert.True(r.GuessRight);
        Assert.False(r.HideGuess);
        Assert.Equal("Trang điểm và tôi cần làm tóc.", f.OnSpeechStart(2));
    }

    [Fact]
    public void ShortFirstMatch_NeedsSecondConsecutive()
    {
        var f = Follower();
        f.OnFinal(0, "Normally I use straighteners.");        // 26 ký tự → chắc luôn
        Assert.True(f.Following);
        var g = new ScriptFollower([("So.", "Vậy."), ("Okay.", "Được."), ("Let's go now everybody.", "Đi nào mọi người.")]);
        g.OnFinal(0, "So.");
        Assert.False(g.Following);                             // ngắn: chưa chắc
        g.OnFinal(1, "Okay.");
        Assert.True(g.Following);                              // 2 câu liền nhau
        Assert.Equal("Đi nào mọi người.", g.OnSpeechStart(2));
    }

    [Fact]
    public void Partial_ShowsNextLine_OnlyWhenHeadMatches()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        Assert.Equal(Lines[1].Item2, f.OnPartial(1, "I'm going to film"));   // khớp đầu câu kế tiếp → hiện
        Assert.Null(f.OnPartial(1, "I'm going to film a video"));             // vẫn khớp → giữ (không hiện lại)
        Assert.True(f.OnFinal(1, "I'm going to film a video about how I do.").GuessRight);

        var g = Follower();
        g.OnFinal(0, Lines[0].Item1);
        Assert.Null(g.OnPartial(1, "Totally different words here"));          // không khớp → không hiện gì

        var h = Follower();
        h.OnFinal(0, Lines[0].Item1);
        h.OnPartial(1, "I'm going to film");
        Assert.Equal(ScriptFollower.Withdraw, h.OnPartial(1, "Totally different words here now")); // đã hiện mà sai → ẩn
    }

    [Fact]
    public void Partial_MatchesLineAfterNext_WhenOneWasSkipped()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        Assert.Equal(Lines[2].Item2, f.OnPartial(1, "My makeup and I"));
        Assert.True(f.OnFinal(1, "My makeup and I need to do my hair.").GuessRight);
    }

    [Fact]
    public void Partial_TooShort_Ignored()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        Assert.Null(f.OnPartial(1, "I'm"));
    }

    [Fact]
    public void Seek_WrongGuessHidden_RelocatesFarAway()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        f.OnSpeechStart(1);                                    // đoán câu 1
        var r = f.OnFinal(1, "While I wait, today I have a day off.");  // khách tua tới câu 6
        Assert.True(r.HideGuess);
        Assert.Equal("Trong lúc chờ, hôm nay tôi được nghỉ.", r.Vietnamese);
        Assert.Equal("Tôi rất thích viết nên khi được nghỉ.", f.OnSpeechStart(2)); // đoán tiếp từ vị trí mới
    }

    [Fact]
    public void TwoWrongGuessesInARow_StopsGuessingUntilRelocked()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        f.OnSpeechStart(1);
        f.OnFinal(1, "Something we never heard before at all.");  // sai 1 (câu mới)
        f.OnSpeechStart(2);
        f.OnFinal(2, "Another brand new sentence for this test.");  // sai 2
        Assert.False(f.Following);
        Assert.Null(f.OnSpeechStart(3));
        f.OnFinal(3, "Normally I use straighteners.");             // dò lại chắc chắn (câu dài)
        Assert.True(f.Following);
        Assert.NotNull(f.OnSpeechStart(4));
    }

    [Fact]
    public void NewSentence_InsertedAtRightPlace()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        f.OnSpeechStart(1);
        var r = f.OnFinal(1, "This bit was skipped last time I watched.");
        Assert.Null(r.Vietnamese);                              // dịch như thường
        f.OnTranslated(1, "Đoạn này lần trước bỏ qua.");
        Assert.Equal(Lines.Length + 1, f.Count);
        // Lần sau đi qua đây: câu mới đã nằm ngay sau câu 0.
        var g = new ScriptFollower([]);
        Assert.Null(g.OnSpeechStart(0));
        var h = Follower();
        h.OnFinal(0, Lines[0].Item1);
        h.OnFinal(1, "This bit was skipped last time I watched.");
        h.OnTranslated(1, "Đoạn này lần trước bỏ qua.");
        Assert.Equal("Tôi sẽ quay một video về cách tôi làm.", h.OnSpeechStart(2));
    }

    [Fact]
    public void DifferentCut_StillMatchesNearPosition()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        f.OnSpeechStart(1);
        // Lần này SenseVoice cắt câu ngắn hơn một chút.
        var r = f.OnFinal(1, "I'm going to film a video about");
        Assert.True(r.GuessRight);
    }

    [Fact]
    public void TwoSavedLinesHeardAsOne_Matches_AndAdvancesTwo()
    {
        var f = new ScriptFollower([("I'm going to film a video about how I do.", "Tôi sẽ quay video."),
            ("As well.", "Nữa."), ("So.", "Vậy."), ("Let's go everybody, here we are.", "Đi nào mọi người.")]);
        f.OnFinal(0, "I'm going to film a video about how I do.");
        f.OnSpeechStart(1);
        var r = f.OnFinal(1, "As well so.");
        Assert.Equal("Nữa. Vậy.", r.Vietnamese);
        Assert.Equal("Đi nào mọi người.", f.OnSpeechStart(2));
    }

    [Fact]
    public void OneNewSentence_KeepsFollowing_TwoInARowStops()
    {
        var f = Follower();
        f.OnFinal(0, Lines[0].Item1);
        f.OnSpeechStart(1);
        var r = f.OnFinal(1, "Today.");                 // câu lần trước không có (cắt mất)
        Assert.True(r.HideGuess);
        Assert.True(f.Following);                       // vẫn theo
        Assert.NotNull(f.OnSpeechStart(2));
        f.OnFinal(2, "Something brand new that we never heard.");
        Assert.False(f.Following);                      // 2 câu mới liền nhau: thôi đoán
    }

    [Fact]
    public void DuplicatesFromRewatching_Ignored()
    {
        var f = new ScriptFollower(Lines.Concat(Lines));
        Assert.Equal(Lines.Length, f.Count);
    }

    [Fact]
    public void MemoryScript_KeepsFileOrder()
    {
        string dir = Path.Combine(Path.GetTempPath(), "subio-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        using var m = SubtitleMemory.Open("t", dir);
        m.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "First line here.", "Câu một.", "m"));
        m.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Second.", null, "m"));
        m.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Third line here.", "Câu ba.", "m"));
        var s = m.Script();
        Assert.Equal(2, s.Count);
        Assert.Equal("Câu một.", s[0].Vietnamese);
        Assert.Equal("Câu ba.", s[1].Vietnamese);
    }

    [Fact]
    public void Board_GuessShownThenCleared()
    {
        var b = new SubtitleBoard();
        var t0 = DateTime.UtcNow;
        b.SetGuess(5, "Câu đoán.");
        Assert.Equal("Câu đoán.", b.Compose(Subio.Core.Translation.SubtitleMode.Vietnamese, true, t0).Bottom.Text);
        b.ClearTranslation(5);
        Assert.Equal(SubtitleBoard.Waiting, b.Compose(Subio.Core.Translation.SubtitleMode.Vietnamese, true, t0).Bottom.Text);
    }
}
