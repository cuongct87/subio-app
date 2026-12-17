using System.Globalization;
using System.Text;

namespace Subio.Core.Diagnostics;

/// <summary>
/// CER (Character Error Rate): số ký tự phải sửa (thêm, bớt, thay) để biến chữ nhận được thành đáp án,
/// chia cho số ký tự của đáp án. 0 = khớp hoàn toàn; có thể lớn hơn 1 nếu chữ nhận được dài hơn nhiều.
/// Trước khi so: đổi chữ thường, bỏ dấu câu, ký hiệu và khoảng trắng (để không phạt cách ngắt câu).
/// </summary>
public static class CharacterErrorRate
{
    public static double Compute(string reference, string hypothesis)
    {
        var r = Normalize(reference);
        var h = Normalize(hypothesis);
        if (r.Length == 0) return h.Length == 0 ? 0 : 1;
        return (double)EditDistance(r, h) / r.Length;
    }

    /// <summary>Tách thành các ký tự (Rune) chỉ gồm chữ cái và chữ số, chữ thường, chuẩn Unicode NFC.</summary>
    public static int[] Normalize(string text)
    {
        var runes = new List<int>(text.Length);
        foreach (var rune in text.Normalize(NormalizationForm.FormC).EnumerateRunes())
        {
            if (!Rune.IsLetterOrDigit(rune)) continue;
            runes.Add(Rune.ToLowerInvariant(rune).Value);
        }
        return runes.ToArray();
    }

    /// <summary>Khoảng cách Levenshtein, bộ nhớ O(n).</summary>
    public static int EditDistance(ReadOnlySpan<int> a, ReadOnlySpan<int> b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) previous[j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    public static string Format(double cer) => (cer * 100).ToString("F1", CultureInfo.InvariantCulture) + "%";
}
