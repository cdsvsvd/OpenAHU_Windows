using System.Windows;
using System.Windows.Controls;
namespace OpenAHU.Desktop.Features.Home;
public partial class HomeView : UserControl
{
    public event Action<string>? NavigateRequested;
    public event EventHandler? ProfileRequested;
    private void Profile_Click(object sender, RoutedEventArgs e) => ProfileRequested?.Invoke(this, EventArgs.Empty);
    public HomeView() => InitializeComponent();
    private void Shortcut_Click(object sender, RoutedEventArgs e) { if (sender is Button { Tag: string key }) NavigateRequested?.Invoke(key); }
}
