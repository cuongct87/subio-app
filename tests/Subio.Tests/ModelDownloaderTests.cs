using System.Net;
using System.Security.Cryptography;
using Subio.Core.Download;

namespace Subio.Tests;

public class ModelDownloaderTests
{
    private sealed class FixedHandler(byte[] body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
        }
    }

    private static readonly byte[] Body = "subio model test"u8.ToArray();
    private static string Sha(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static ModelInfo Model(string sha) =>
        new("Test", "test.bin", new Uri("https://example.invalid/test.bin"), Body.Length, sha);

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "subio-dl-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task CorrectHash_SavesFile_AndReusesIt()
    {
        string dir = TempDir();
        try
        {
            var handler = new FixedHandler(Body);
            var downloader = new ModelDownloader(new HttpClient(handler), dir);
            var model = Model(Sha(Body).ToUpperInvariant());

            string path = await downloader.EnsureAsync(model, null, default);
            await downloader.EnsureAsync(model, null, default);

            Assert.Equal(Body, File.ReadAllBytes(path));
            Assert.Equal(1, handler.Calls);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task WrongHash_DeletesFile_AndThrows()
    {
        string dir = TempDir();
        try
        {
            var downloader = new ModelDownloader(new HttpClient(new FixedHandler(Body)), dir);
            var model = Model(new string('0', 64));

            await Assert.ThrowsAsync<InvalidDataException>(() => downloader.EnsureAsync(model, null, default));

            Assert.Empty(Directory.GetFiles(dir));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task CorruptedExistingFile_IsReplaced()
    {
        string dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            var corrupted = (byte[])Body.Clone();
            corrupted[0] ^= 0xFF;
            File.WriteAllBytes(Path.Combine(dir, "test.bin"), corrupted);

            var handler = new FixedHandler(Body);
            var downloader = new ModelDownloader(new HttpClient(handler), dir);
            string path = await downloader.EnsureAsync(Model(Sha(Body)), null, default);

            Assert.Equal(Body, File.ReadAllBytes(path));
            Assert.Equal(1, handler.Calls);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
