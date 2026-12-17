using System.Diagnostics;
using System.Windows;

namespace Subio.App;

/// <summary>Việc 07: hướng dẫn 3 bước lấy khóa Gemini miễn phí, mở trang tạo khóa của Google AI Studio.</summary>
public partial class KeyHelpWindow : Window
{
    public const string ApiKeyPage = "https://aistudio.google.com/apikey";

    public KeyHelpWindow() => InitializeComponent();

    public static void OpenPage() => Process.Start(new ProcessStartInfo(ApiKeyPage) { UseShellExecute = true });

    private void OnOpenPage(object sender, RoutedEventArgs e) => OpenPage();
}
