namespace Subio.Core;

/// <summary>Thư mục dữ liệu của app (model, log). Trên Windows: %LOCALAPPDATA%\Subio.</summary>
public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Subio");

    public static string Models => Path.Combine(Root, "models");

    public static string Logs => Path.Combine(Root, "logs");
}
