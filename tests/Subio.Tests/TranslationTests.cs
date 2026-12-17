using System.Text.Json.Nodes;
using Subio.Core.Asr;
using Subio.Core.Translation;

namespace Subio.Tests;

public class TranslationTests
{
    [Theory]
    [InlineData("ja", ChineseScript.Simplified, AsrEngine.SenseVoice)]
    [InlineData("en", ChineseScript.Simplified, AsrEngine.SenseVoice)]
    [InlineData("ko", ChineseScript.Simplified, AsrEngine.SenseVoice)]
    [InlineData("zh", ChineseScript.Simplified, AsrEngine.SenseVoice)]
    [InlineData("zh", ChineseScript.Traditional, AsrEngine.SenseVoice)]
    [InlineData("auto", ChineseScript.Simplified, AsrEngine.SenseVoice)]
    [InlineData("es", ChineseScript.Simplified, AsrEngine.Whisper)]
    public void Chooser_FollowsFounderRule(string lang, ChineseScript script, AsrEngine expected)
    {
        Assert.Equal(expected, AsrEngineChooser.Choose(lang, script));
    }

    [Fact]
    public void Body_IsStatelessAndHasThinkingOnlyFor3xFlashLite()
    {
        var body = GeminiClient.BuildBody("gemini-3.1-flash-lite", "sys", [new GeminiText("hi")], 256);
        Assert.False((bool)body["store"]!);
        Assert.Equal("minimal", (string?)body["generation_config"]!["thinking_level"]);
        Assert.Equal("text", (string?)body["input"]![0]!["type"]);

        var old = GeminiClient.BuildBody("gemini-3.8-flash", "sys", [new GeminiAudio([1, 2, 3], "audio/wav")], 256);
        Assert.Null(old["generation_config"]!["thinking_level"]);
        Assert.Equal("AQID", (string?)old["input"]![0]!["data"]);
    }

    [Fact]
    public void Response_TakesModelOutputTextAndUsage()
    {
        const string json = """
            {"usage":{"total_input_tokens":40,"total_output_tokens":12,"total_thought_tokens":3},
             "steps":[{"type":"thought","signature":"x"},
                      {"type":"model_output","content":[{"type":"text","text":" Xin chào "}]}]}
            """;
        var (text, input, output, thought) = GeminiClient.ParseResponse(json);
        Assert.Equal("Xin chào", text);
        Assert.Equal((40, 12, 3), (input, output, thought));
    }

    [Fact]
    public void Prompt_MarksContextAndCurrent()
    {
        string text = GeminiTranslator.UserText(new TranslationRequest("今日は", ["おはよう", "元気？"], "ja"));
        Assert.Equal("PREVIOUS:\nおはよう\n元気？\nCURRENT:\n今日は", text);
    }

    [Fact]
    public void Reply_DropsEchoedOriginalAndLabels()
    {
        var req = new TranslationRequest("그리고 와이파이 사용할 수 있나요?", ["콜라 한 병 주세요."], "ko");
        Assert.Equal("Cho hỏi ở đây có dùng được Wi-Fi không ạ?",
            GeminiTranslator.CleanReply("그리고 와이파이 사용할 수 있나요?\nCho hỏi ở đây có dùng được Wi-Fi không ạ?", req));
        Assert.Equal("Xin chào.", GeminiTranslator.CleanReply("CURRENT:\nXin chào.", req));
        Assert.Equal("Xin chào.", GeminiTranslator.CleanReply("Xin chào.", req));
    }

    [Fact]
    public void Pricing_UsesPublishedPerMillionRates()
    {
        // gemini-3.1-flash-lite: $0.25 / 1M token chữ vào, $0.50 âm thanh vào, $1.50 / 1M token ra.
        Assert.Equal(0.00175m, GeminiPricing.Cost("gemini-3.1-flash-lite", 1000, 0, 1000));
        Assert.Equal(0.0005m, GeminiPricing.Cost("gemini-3.1-flash-lite", 0, 1000, 0));
        Assert.Equal(0m, GeminiPricing.Cost("model-la", 1000, 0, 1000));
    }

    [Fact]
    public void Memory_ReusesTranslationAcrossSessions()
    {
        string dir = Path.Combine(Path.GetTempPath(), "subio-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var m = SubtitleMemory.Open("chrome | Video A - YouTube", dir))
                m.Add(new SubtitleEntry(DateTimeOffset.Now, "ja", "SenseVoice", "こんにちは。", "Xin chào.", "gemini-3.1-flash-lite"));

            using var again = SubtitleMemory.Open("chrome | Video A - YouTube", dir);
            Assert.Equal(1, again.Count);
            Assert.True(again.HasTranslations);
            Assert.Equal("Xin chào.", again.Lookup("こんにちは")); // khác dấu câu vẫn khớp
            Assert.Null(again.Lookup("さようなら"));

            using var other = SubtitleMemory.Open("chrome | Video B - YouTube", dir);
            Assert.Null(other.Lookup("こんにちは"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Memory_MatchesNearlySameSentence()
    {
        string dir = Path.Combine(Path.GetTempPath(), "subio-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var m = SubtitleMemory.Open("vlc | phim", dir);
            m.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "SenseVoice",
                "I think we should go to the station before it gets dark.", "Mình nghĩ nên ra ga trước khi trời tối.", null));
            // Khác 1 chữ cái trên ~45 ký tự (≈ 98% giống): dùng lại.
            Assert.Equal("Mình nghĩ nên ra ga trước khi trời tối.", m.Lookup("I think we should go to the station before it get dark"));
            // Khác hẳn nửa câu: không dùng lại.
            Assert.Null(m.Lookup("I think we should go home now."));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("abc", "abc", 1.0)]
    [InlineData("abcdefghij", "abcdefghix", 0.9)]
    [InlineData("abcd", "", 0.0)]
    public void Similarity_IsOneMinusEditRatio(string a, string b, double expected)
    {
        Assert.Equal(expected, SubtitleMemory.Similarity(a, b), 3);
    }

    [Fact]
    public void Chinese_SimplifiedToTaiwanTraditional()
    {
        // s2twp đổi cả từ ngữ kiểu Đài Loan: 软件 → 軟體, 网络 → 網路.
        Assert.Equal("軟體和網路", ChineseConverter.ToTraditional("软件和网络"));
        Assert.Equal("我們今天去學校。", ChineseConverter.ToTraditional("我们今天去学校。"));
    }

    [Fact]
    public void Mode_CyclesVietnameseOriginalBilingual()
    {
        Assert.Equal(SubtitleMode.Original, SubtitleModes.Next(SubtitleMode.Vietnamese));
        Assert.Equal(SubtitleMode.Bilingual, SubtitleModes.Next(SubtitleMode.Original));
        Assert.Equal(SubtitleMode.Vietnamese, SubtitleModes.Next(SubtitleMode.Bilingual));
    }
}
