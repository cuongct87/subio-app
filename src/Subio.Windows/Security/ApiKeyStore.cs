using System.Security.Cryptography;
using System.Text;
using Subio.Core;
using Subio.Core.Translation;

namespace Subio.Windows.Security;

/// <summary>
/// Khóa dịch của người dùng (BYOK), mã hóa bằng Windows DPAPI theo tài khoản Windows đang đăng nhập:
/// chỉ chính tài khoản này trên chính máy này giải mã được. Khóa không bao giờ ghi ra log, settings.json hay Git.
/// Việc 08: mỗi nơi bán khóa một file (Google: <c>gemini-key.bin</c> như cũ; shop: <c>key-&lt;mã shop&gt;.bin</c>),
/// và một file chữ thường <c>key-provider.txt</c> ghi nơi đang dùng (không bí mật). Lưu khóa shop không xóa khóa Google.
/// </summary>
public static class ApiKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Subio.GeminiKey.v1");
    private static readonly Dictionary<string, string> Cache = new();
    private static readonly object Lock = new();

    public static string FilePath => FileFor(ActiveProviderId);

    public static string FileFor(string providerId) =>
        Path.Combine(AppPaths.Root, providerId == KeyProviders.Google.Id ? "gemini-key.bin" : $"key-{providerId}.bin");

    private static string ActiveFile => Path.Combine(AppPaths.Root, "key-provider.txt");

    /// <summary>Nơi bán của khóa đang dùng. Chưa ghi thì: Google nếu có khóa Google, không thì shop đầu tiên có khóa, không thì Google.</summary>
    public static string ActiveProviderId
    {
        get
        {
            try
            {
                if (File.Exists(ActiveFile))
                {
                    string id = File.ReadAllText(ActiveFile).Trim();
                    if (KeyProviders.Find(id) is not null) return id;
                }
            }
            catch (IOException) { }
            return KeyProviders.All.FirstOrDefault(p => File.Exists(FileFor(p.Id)))?.Id ?? KeyProviders.Google.Id;
        }
        set
        {
            if (KeyProviders.Find(value) is null) throw new ArgumentException("Nơi bán khóa không có trong danh sách.", nameof(value));
            Directory.CreateDirectory(AppPaths.Root);
            File.WriteAllText(ActiveFile, value);
        }
    }

    public static KeyProvider ActiveProvider => KeyProviders.Find(ActiveProviderId) ?? KeyProviders.Google;

    public static bool HasKey => Load() is not null;

    /// <summary>Khóa đang dùng.</summary>
    public static string? Load() => Load(ActiveProviderId);

    public static string? Load(string providerId)
    {
        lock (Lock)
        {
            if (Cache.TryGetValue(providerId, out var cached)) return cached;
            try
            {
                string path = FileFor(providerId);
                if (!File.Exists(path)) return null;
                var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
                return Cache[providerId] = Encoding.UTF8.GetString(plain);
            }
            catch (CryptographicException)
            {
                return null; // file của tài khoản / máy khác, hoặc hỏng
            }
        }
    }

    /// <summary>Lưu khóa cho nơi đang dùng (giữ như cũ cho các chỗ gọi của việc 07).</summary>
    public static void Save(string key) => Save(ActiveProviderId, key);

    /// <summary>Lưu khóa của một nơi bán và chọn nơi đó làm nơi đang dùng.</summary>
    public static void Save(string providerId, string key)
    {
        key = key.Trim();
        if (key.Length == 0) throw new ArgumentException("Khóa rỗng.", nameof(key));
        Directory.CreateDirectory(AppPaths.Root);
        var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(key), Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FileFor(providerId), cipher);
        lock (Lock) Cache[providerId] = key;
        ActiveProviderId = providerId;
    }

    /// <summary>Xóa khóa đang dùng.</summary>
    public static void Delete() => Delete(ActiveProviderId);

    public static void Delete(string providerId)
    {
        lock (Lock) Cache.Remove(providerId);
        string path = FileFor(providerId);
        if (File.Exists(path)) File.Delete(path);
    }
}
