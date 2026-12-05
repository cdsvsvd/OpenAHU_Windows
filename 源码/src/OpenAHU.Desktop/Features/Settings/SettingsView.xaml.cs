using System.Windows.Controls;

namespace OpenAHU.Desktop.Features.Settings;

public partial class SettingsView : UserControl
{
    public event EventHandler? SchoolLoginRequested;
    private void SchoolLogin_Click(object sender, System.Windows.RoutedEventArgs e) => SchoolLoginRequested?.Invoke(this,EventArgs.Empty);
    public SettingsView() => InitializeComponent();
}

