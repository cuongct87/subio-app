using Subio.Core.Diagnostics;

namespace Subio.Tests;

public class CharacterErrorRateTests
{
    [Fact]
    public void Identical_IsZero_IgnoringPunctuationCaseAndSpaces()
    {
        Assert.Equal(0, CharacterErrorRate.Compute("Hello, world!", "hello world"));
        Assert.Equal(0, CharacterErrorRate.Compute("おはようございます。", "おはよう ございます"));
    }

    [Fact]
    public void KoreanParticleError_CountsOneCharacter()
    {
        // "교실에 시계가 있어요" → bỏ khoảng trắng còn 9 ký tự; sai 에 → 의 là 1 ký tự.
        double cer = CharacterErrorRate.Compute("교실에 시계가 있어요", "교실의 시계가 있어요");
        Assert.Equal(1.0 / 9, cer, 6);
    }

    [Fact]
    public void Insertions_Deletions_Substitutions()
    {
        Assert.Equal(3, CharacterErrorRate.EditDistance(
            CharacterErrorRate.Normalize("kitten"), CharacterErrorRate.Normalize("sitting")));
        Assert.Equal(1.0, CharacterErrorRate.Compute("abc", ""), 6);
        Assert.Equal(0.5, CharacterErrorRate.Compute("好不好呀", "好不"), 6);
    }

    [Fact]
    public void EmptyReference()
    {
        Assert.Equal(0, CharacterErrorRate.Compute("", "..."));
        Assert.Equal(1, CharacterErrorRate.Compute("", "abc"));
    }
}
