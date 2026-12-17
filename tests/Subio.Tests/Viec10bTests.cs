using Subio.Core.Display;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Việc 10b: chế độ Tiếng Việt chỉ hiện tiếng Việt, dịch sớm, gộp câu cụt, giữ câu đủ lâu.</summary>
public class Viec10bTests
{
    private static readonly DateTime T0 = new(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);

    // ---------- SubtitleBoard: chế độ Tiếng Việt ----------

    [Fact]
    public void Vietnamese_NeverShowsOriginalWhileWaiting()
    {
        var b = new SubtitleBoard();
        b.SetPartial(0, "And to practice your listening");
        var f = b.Compose(SubtitleMode.Vietnamese, true, T0);
        Assert.Equal(SubtitleBoard.Waiting, f.Bottom.Text);
        Assert.Equal(LineStyle.Draft, f.Bottom.Style);

        b.SetFinal(0, "And to practice your listening.");
        f = b.Compose(SubtitleMode.Vietnamese, true, T0);
        Assert.Equal(SubtitleBoard.Waiting, f.Bottom.Text);
        Assert.DoesNotContain("listening", f.Top.Text + f.Bottom.Text);
    }

    [Fact]
    public void Vietnamese_KeepsPreviousVietnameseUntilNewOneArrives()
    {
        var b = new SubtitleBoard();
        b.SetFinal(0, "Hello.");
        b.SetTranslation(0, "Xin chào.");
        Assert.Equal("Xin chào.", b.Compose(SubtitleMode.Vietnamese, true, T0).Bottom.Text);

        b.SetPartial(1, "This is my second video");
        var f = b.Compose(SubtitleMode.Vietnamese, true, T0.AddSeconds(5));
        Assert.Equal("Xin chào.", f.Bottom.Text); // câu mới chưa có tiếng Việt: giữ câu trước
        Assert.Equal(LineStyle.Final, f.Bottom.Style);
        Assert.DoesNotContain("second", f.Top.Text + f.Bottom.Text);
    }

    [Fact]
    public void Vietnamese_DraftThenFinal_OnSameLine()
    {
        var b = new SubtitleBoard();
        b.SetPartial(0, "This is my second video on");
        b.SetDraft(0, "Đây là video thứ hai của tôi trên");
        var f = b.Compose(SubtitleMode.Vietnamese, true, T0);
        Assert.Equal("Đây là video thứ hai của tôi trên", f.Bottom.Text);
        Assert.Equal(LineStyle.Draft, f.Bottom.Style);
        Assert.True(f.Bottom.Big);

        b.SetFinal(0, "This is my second video on YouTube.");
        b.SetTranslation(0, "Đây là video thứ hai của tôi trên YouTube.");
        f = b.Compose(SubtitleMode.Vietnamese, true, T0.AddSeconds(1));
        Assert.Equal("Đây là video thứ hai của tôi trên YouTube.", f.Bottom.Text);
        Assert.Equal(LineStyle.Final, f.Bottom.Style);
        Assert.Equal("", f.Top.Text); // không nhảy dòng

        b.SetDraft(0, "bản sớm về muộn");          // về sau bản chốt: bỏ
        Assert.Equal("Đây là video thứ hai của tôi trên YouTube.", b.Compose(SubtitleMode.Vietnamese, true, T0.AddSeconds(2)).Bottom.Text);
    }

    [Fact]
    public void Vietnamese_FinalHeldLongEnoughToRead()
    {
        var b = new SubtitleBoard();
        b.SetFinal(0, "A.");
        b.SetTranslation(0, "Câu một.");
        b.Compose(SubtitleMode.Vietnamese, true, T0);            // hiện lúc T0
        b.SetFinal(1, "B.");
        b.SetTranslation(1, "Câu hai.");
        var f = b.Compose(SubtitleMode.Vietnamese, true, T0.AddMilliseconds(500));
        Assert.Equal("Câu một.", f.Bottom.Text);                 // chưa đủ 1,5 s: giữ
        Assert.Equal(T0 + SubtitleBoard.MinHold, f.RecheckAt);
        f = b.Compose(SubtitleMode.Vietnamese, true, T0.AddMilliseconds(1600));
        Assert.Equal("Câu hai.", f.Bottom.Text);
        Assert.Equal("Câu một.", f.Top.Text);                    // câu trước lên dòng trên
        Assert.Null(f.RecheckAt);
    }

    [Theory]
    [InlineData(5, 1.5)]
    [InlineData(40, 2.0)]
    [InlineData(200, 4.0)]
    public void HoldFor_GrowsWithLength(int chars, double seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), SubtitleBoard.HoldFor(new string('a', chars)));

    [Fact]
    public void Vietnamese_FailedTranslation_ShowsWaiting_NotOriginal()
    {
        // Founder 30/11: chế độ Tiếng Việt không tự hiện chữ gốc (tiếng Nhật) thay bản dịch —
        // câu dịch lỗi hiện "…" nhạt thay vì "Hello.".
        var b = new SubtitleBoard();
        b.SetFinal(0, "Hello.");
        b.SetTranslation(0, null);
        var f = b.Compose(SubtitleMode.Vietnamese, true, T0);
        Assert.Equal(SubtitleBoard.Waiting, f.Bottom.Text);
        Assert.Equal(LineStyle.Draft, f.Bottom.Style);
    }

    [Fact]
    public void Vietnamese_MergedFragmentDoesNotWait()
    {
        var b = new SubtitleBoard();
        b.SetFinal(0, "On YouTube and.");
        b.SetMerged(0);
        b.SetFinal(1, "I did try to film a video.");
        b.SetTranslation(1, "Trên YouTube và tôi đã thử quay một video.");
        var f = b.Compose(SubtitleMode.Vietnamese, true, T0);
        Assert.Equal("Trên YouTube và tôi đã thử quay một video.", f.Bottom.Text);
    }

    // ---------- Song ngữ / Tiếng gốc ----------

    [Fact]
    public void Bilingual_MergedSentence_ShowsJoinedOriginal()
    {
        var b = new SubtitleBoard();
        b.SetFinal(0, "Let's go.");
        b.SetFinal(1, "So.");
        b.SetMerged(0);
        b.SetJoinedOriginal(1, "Let's go so.");
        b.SetTranslation(1, "Đi thôi nào.");
        var f = b.Compose(SubtitleMode.Bilingual, true, T0);
        Assert.Equal("Đi thôi nào.", f.Top.Text);
        Assert.Equal("Let's go so.", f.Bottom.Text);
    }

    [Fact]
    public void Bilingual_VietnameseBigOnTop_OriginalSmallBelow()
    {
        var b = new SubtitleBoard();
        b.SetFinal(0, "Hello.");
        b.SetTranslation(0, "Xin chào.");
        var f = b.Compose(SubtitleMode.Bilingual, true, T0);
        Assert.Equal("Xin chào.", f.Top.Text);
        Assert.True(f.Top.Big);
        Assert.Equal("Hello.", f.Bottom.Text);
        Assert.Equal(LineStyle.SmallOriginal, f.Bottom.Style);
        Assert.False(f.Bottom.Big);
    }

    [Fact]
    public void Original_UnchangedBehaviour()
    {
        var b = new SubtitleBoard();
        b.SetFinal(0, "Hello.");
        b.SetTranslation(0, "Xin chào.");
        b.SetPartial(1, "How are");
        var f = b.Compose(SubtitleMode.Original, true, T0);
        Assert.Equal("Hello.", f.Top.Text);
        Assert.Equal("How are", f.Bottom.Text);
        Assert.True(f.Bottom.Italic);
        // Không có khóa: chế độ Tiếng Việt hiện chữ gốc như cũ.
        Assert.Equal("How are", b.Compose(SubtitleMode.Vietnamese, false, T0).Bottom.Text);
    }

    [Fact]
    public void Empty_ShowsListening()
    {
        var b = new SubtitleBoard();
        Assert.Equal(SubtitleBoard.Listening, b.Compose(SubtitleMode.Vietnamese, true, T0).Bottom.Text);
    }

    // ---------- Dịch sớm ----------

    [Theory]
    [InlineData(1000, 3, 0, 0, false)] // ngắn quá
    [InlineData(1500, 3, 0, 0, true)]  // ≥ 1,5 s
    [InlineData(1000, 4, 0, 0, true)]  // ≥ 4 từ
    [InlineData(3000, 6, 1, 4, false)] // đã 1 lần: tối đa 1 dịch sớm / câu (04B)
    [InlineData(3000, 8, 1, 4, false)] // đã 1 lần
    [InlineData(6000, 20, 2, 8, false)] // đã 2 lần
    [InlineData(2000, 1, 0, 0, false)] // 1 từ: không dịch
    public void ShouldDraft_Rules(double ms, int words, int drafts, int lastWords, bool expected) =>
        Assert.Equal(expected, EarlyTranslator.ShouldDraft(ms, words, drafts, lastWords));

    [Theory]
    [InlineData("This is my second video", 5)]
    [InlineData("大座と航民間へ行きたいです", 7)]
    [InlineData("안녕하세요 반갑습니다", 2)]
    public void WordCount_Basics(string text, int words) => Assert.Equal(words, EarlyTranslator.WordCount(text));

    private sealed class CountingTranslator : ITranslator
    {
        public int Calls;
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct) => throw new NotSupportedException();
        public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            await Gate.Task.WaitAsync(ct);
            return new BatchTranslationResult(request.Texts.Select(t => "VI " + t).ToList(), 1, 1, 0, 1, "m");
        }
    }

    [Fact]
    public async Task Early_AtMostOneDraftPerSentence_AndOneInFlight()
    {
        var t = new CountingTranslator();
        using var early = new EarlyTranslator(t, null);
        var got = new List<string>();
        early.DraftReady += (_, e) => { lock (got) got.Add(e.Vietnamese); };
        early.OnPartial(0, "This is my second video", 1500, "en");
        early.OnPartial(0, "This is my second video on YouTube and I did", 2500, "en"); // lần trước đang gọi: bỏ
        Assert.Equal(1, t.Calls);
        t.Gate.SetResult();
        await Task.Delay(50);
        early.OnPartial(0, "This is my second video on YouTube and I did try", 3000, "en");
        early.OnPartial(0, "This is my second video on YouTube and I did try to film a video", 4000, "en");
        await Task.Delay(50);
        Assert.Equal(1, t.Calls); // tối đa 1 lần / câu (04B: trước đây 2)
        Assert.Single(got);
    }

    [Fact]
    public async Task Early_ResultAfterFinal_IsDropped()
    {
        var t = new CountingTranslator();
        using var early = new EarlyTranslator(t, null);
        int drafts = 0;
        early.DraftReady += (_, _) => Interlocked.Increment(ref drafts);
        early.OnPartial(3, "And now we wait until it beeps", 2000, "en");
        early.OnFinal(3, "And now we wait until it beeps.");
        t.Gate.SetResult();
        await Task.Delay(50);
        Assert.Equal(0, drafts);
        early.OnPartial(3, "late partial of the same sentence again", 2000, "en"); // câu đã chốt: không gọi
        Assert.Equal(1, t.Calls);
    }

    [Fact]
    public void Early_SkipsSentenceAlreadyInMemory()
    {
        string dir = Path.Combine(Path.GetTempPath(), "subio-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        using var mem = SubtitleMemory.Open("t", dir);
        mem.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "And to practice your listening", "Và để luyện nghe", "m"));
        var t = new CountingTranslator();
        using var early = new EarlyTranslator(t, mem);
        early.OnPartial(0, "And to practice your listening", 2000, "en");
        Assert.Equal(0, t.Calls);
    }

    // ---------- Gộp câu cụt ----------

    [Theory]
    [InlineData("On YouTube and.", true)]
    [InlineData("As well so.", true)]
    [InlineData("A mess.", true)]
    [InlineData("Okay.", true)]
    [InlineData("I really enjoy writing so when I have a day off.", false)]
    [InlineData("This is my second video.", false)]
    [InlineData("大座と航民間へ行きたいです。", false)]
    [InlineData("はい。", true)]
    [InlineData("東京の", true)]                         // rất ngắn (< 4 ký tự): vẫn gộp
    [InlineData("大学に行くので", false)]                 // trợ từ cuối câu: không gộp nữa (founder 14:45)
    [InlineData("你的周末和我的周末所以", false)]
    [InlineData("오늘은 날씨가 좋아요 그리고", false)]
    [InlineData("오늘은 날씨가 좋아요", false)]
    public void IsFragment_Rules(string text, bool expected) => Assert.Equal(expected, FragmentJoiner.IsFragment(text));

    [Fact]
    public void Joiner_JoinsFragmentWithNext()
    {
        var j = new FragmentJoiner();
        Assert.Empty(j.Add(4, "On YouTube and.", 0));
        var jobs = j.Add(5, "I did try to film a video the other day.", 1000);
        var job = Assert.Single(jobs);
        Assert.Equal(5, job.Index);
        Assert.Equal("On YouTube and I did try to film a video the other day.", job.Text);
        Assert.Equal([4], job.MergedIndices);
    }

    [Fact]
    public void Joiner_DoesNotHoldMoreThan2_5s()
    {
        var j = new FragmentJoiner();
        Assert.Empty(j.Add(1, "So.", 0));
        Assert.Null(j.Tick(2000));
        var job = j.Tick(2600);
        Assert.NotNull(job);
        Assert.Equal("So.", job!.Text);
        Assert.Empty(job.MergedIndices);

        // Câu sau tới muộn hơn 2,5 s: mẩu cũ đi một mình, câu mới đi riêng.
        Assert.Empty(j.Add(2, "A mess.", 3000));
        var two = j.Add(3, "Normally I use straighteners.", 6000);
        Assert.Equal(2, two.Count);
        Assert.Equal("A mess.", two[0].Text);
        Assert.Equal("Normally I use straighteners.", two[1].Text);
    }

    [Fact]
    public void Joiner_JapaneseJoinedWithoutSpace()
    {
        var j = new FragmentJoiner();
        Assert.Empty(j.Add(0, "東京の", 0));
        var job = Assert.Single(j.Add(1, "大学に行きます。", 500));
        Assert.Equal("東京の大学に行きます。", job.Text);
    }

    [Fact]
    public void Joiner_MaxThreePieces()
    {
        var j = new FragmentJoiner();
        Assert.Empty(j.Add(0, "So.", 0));
        Assert.Empty(j.Add(1, "Okay.", 100));
        var job = Assert.Single(j.Add(2, "Yes.", 200));
        Assert.Equal([0, 1], job.MergedIndices);
        Assert.Null(j.FlushAll());
    }
}
