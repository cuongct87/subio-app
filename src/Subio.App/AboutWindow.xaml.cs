using System.Windows;
using Subio.Core.Asr;

namespace Subio.App;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        SenseVoiceLine.Text = SenseVoiceModel.Attribution;
    }
}
