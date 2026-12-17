using System.Diagnostics;
using Subio.Core.Diagnostics;

namespace Subio.Tests;

public class LatencyTests
{
    [Fact]
    public void Stats_ComputeAverageMinMax()
    {
        var stats = new LatencyStats();
        stats.Add(100);
        stats.Add(300);
        stats.Add(200);

        Assert.Equal(3, stats.Count);
        Assert.Equal(200, stats.Average, 6);
        Assert.Equal(100, stats.Min);
        Assert.Equal(300, stats.Max);
    }

    [Fact]
    public void Stats_EmptyAverage_IsNaN()
    {
        Assert.True(double.IsNaN(new LatencyStats().Average));
    }

    [Fact]
    public void ElapsedMs_ConvertsStopwatchTicks()
    {
        Assert.Equal(500, LatencyStats.ElapsedMs(0, Stopwatch.Frequency / 2), 3);
    }

    [Fact]
    public void Logger_WritesLines_AndSummaryWithAverage()
    {
        string dir = Path.Combine(Path.GetTempPath(), "subio-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path;
            using (var logger = new LatencyLogger(dir, "test"))
            {
                logger.Record(400, 300, 2000, "ja", "こんにちは");
                logger.Record(600, 500, 3000, "ko", "안녕하세요");
                path = logger.FilePath;
            }

            string text = File.ReadAllText(path);
            Assert.Contains("こんにちは", text);
            Assert.Contains("안녕하세요", text);
            Assert.Contains("Độ trễ TB: 500 ms", text);
            Assert.Contains("(2 đoạn", text);
            Assert.Contains("p50 400 ms", text);
            Assert.Contains("p95 600 ms", text);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
