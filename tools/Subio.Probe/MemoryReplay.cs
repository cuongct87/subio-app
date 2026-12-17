using Subio.Core.Translation;

/// <summary>
/// Việc 10 mục 7: đo khả năng dùng lại phụ đề đã lưu khi xem lại cùng video, từ 2 log độ trễ thật (không gọi API).
/// Bộ nhớ = mọi câu chính thức của lượt 1, mỗi câu một bản dịch giả "#số" (để biết khớp vào câu nào).
/// </summary>
internal static class MemoryReplay
{
    private static List<string> Sentences(string log) =>
        File.ReadLines(log)
            .Where(l => l.Length > 0 && char.IsDigit(l[0]) && !l.Contains("\tdich\t"))
            .Select(l => l.Split('\t'))
            .Where(p => p.Length >= 6 && !string.IsNullOrWhiteSpace(p[5]))
            .Select(p => p[5])
            .ToList();

    public static int Run(string log1, string log2)
    {
        var first = Sentences(log1);
        var second = Sentences(log2);
        string dir = Path.Combine(Path.GetTempPath(), "subio-replay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var mem = SubtitleMemory.Open("replay", dir);
            for (int i = 0; i < first.Count; i++)
                mem.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "sense", first[i], $"#{i + 1}", "m"));

            int oldHits = 0, newHits = 0;
            Console.WriteLine($"Lượt 1: {first.Count} câu, lượt 2: {second.Count} câu.");
            Console.WriteLine("stt\tcũ\tmới\tcâu lượt 2");
            for (int i = 0; i < second.Count; i++)
            {
                string? o = mem.Lookup(second[i], splitMerge: false);
                string? n = mem.Lookup(second[i]);
                if (o is not null) oldHits++;
                if (n is not null) newHits++;
                Console.WriteLine($"{i + 1}\t{o ?? "-"}\t{n ?? "-"}\t{second[i]}");
            }
            Console.WriteLine($"KẾT QUẢ: cách cũ lấy từ bộ nhớ {oldHits}/{second.Count} ({100.0 * oldHits / Math.Max(1, second.Count):0}%), " +
                              $"cách mới {newHits}/{second.Count} ({100.0 * newHits / Math.Max(1, second.Count):0}%).");
            return 0;
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
