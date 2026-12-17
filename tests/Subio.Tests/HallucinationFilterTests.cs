using Subio.Core.Asr;

namespace Subio.Tests;

public class HallucinationFilterTests
{
    private const double Silent = 300;   // đoạn gần như không có tiếng nói
    private const double Speech = 4000;  // đoạn có người nói thật

    [Theory]
    [InlineData("(字幕:JT)")]
    [InlineData("（字幕：小明）")]
    [InlineData("字幕由Amara.org社区提供")]
    [InlineData("中文字幕：某某字幕组")]
    [InlineData("Subtitles by the Amara.org community")]
    [InlineData("한글자막 by 한효정")]
    public void Credits_AreAlwaysRemoved(string text)
    {
        Assert.Equal("", HallucinationFilter.Clean(text, Speech));
    }

    [Fact]
    public void Credit_InsideRealSentence_KeepsTheSentence()
    {
        Assert.Equal("我週末完全沒有這種享受。",
            HallucinationFilter.Clean("我週末完全沒有這種享受。 (字幕:JT)", Speech));
    }

    [Theory]
    [InlineData("ご視聴ありがとうございました")]
    [InlineData("チャンネル登録よろしくお願いします")]
    [InlineData("시청해주셔서 감사합니다.")]
    [InlineData("谢谢大家观看")]
    [InlineData("请不吝点赞 订阅 转发 打赏支持明镜与点点栏目")]
    [InlineData("Thank you for watching!")]
    public void Outros_RemovedOnlyWhenAlmostSilent(string text)
    {
        Assert.Equal("", HallucinationFilter.Clean(text, Silent));
        Assert.NotEqual("", HallucinationFilter.Clean(text, Speech));
    }

    [Theory]
    [InlineData("んんんん", "")]
    [InlineData("ありがとうございましたいいえんんんんんんんんんん", "ありがとうございましたいいえ")]
    [InlineData("啊啊啊啊啊啊", "")]
    [InlineData("はいはいはいはいはい", "はい")]
    [InlineData("……", "")]
    public void Repeats_AreCollapsed(string text, string expected)
    {
        Assert.Equal(expected, HallucinationFilter.Clean(text, Speech));
    }

    [Theory]
    [InlineData("The quick brown fox jumps over the lazy dog.")]
    [InlineData("교실에 시계가 있어요.")]
    [InlineData("すみません、牛乳はどこですか?")]
    [InlineData("好不好?当然好。")]
    [InlineData("I said hello, hello, hello.")]
    [InlineData("1000 người")]
    public void NormalSpeech_IsUnchanged(string text)
    {
        Assert.Equal(text, HallucinationFilter.Clean(text, Speech));
    }

    [Fact]
    public void Empty_And_PunctuationOnly_BecomeEmpty()
    {
        Assert.Equal("", HallucinationFilter.Clean("", Speech));
        Assert.Equal("", HallucinationFilter.Clean(" 。 ", Speech));
    }
}
