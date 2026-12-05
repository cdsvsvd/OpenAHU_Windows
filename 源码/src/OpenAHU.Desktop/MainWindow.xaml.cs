using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using OpenAHU.Desktop.Shell;
namespace OpenAHU.Desktop;
public partial class MainWindow : Window
{
    public event EventHandler? LogoutRequested;
    private void AccountMenu_Click(object sender, RoutedEventArgs e)
    {
        AccountButton.ContextMenu.PlacementTarget = HeaderBar;
        AccountButton.ContextMenu.HorizontalOffset = Math.Clamp(AccountButton.TranslatePoint(new Point(0,0), HeaderBar).X, 0, Math.Max(0, HeaderBar.ActualWidth - 258));
        AccountButton.ContextMenu.Placement = PlacementMode.Bottom;
        AccountButton.ContextMenu.IsOpen = !AccountButton.ContextMenu.IsOpen;
    }
    private void Profile_Click(object sender, RoutedEventArgs e)
    {
        var profile = (DataContext as ShellViewModel)?.Profile;
        AccountButton.ContextMenu.IsOpen = false;
        var page = new ProfilePage(profile);
        page.ReturnRequested += (_, _) => { ProfileHost.Visibility = Visibility.Collapsed; ProfileHost.Content = null; };
        ProfileHost.Content = page;
        ProfileHost.Visibility = Visibility.Visible;
    }
    private void Logout_Click(object sender, RoutedEventArgs e) => LogoutRequested?.Invoke(this, EventArgs.Empty);
    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => TryAutoOpenSchool();
        DataContextChanged += (_, e) => {
            if (e.OldValue is ShellViewModel old) { old.ProfileRequested -= ShowProfile; old.SchoolLoginRequested -= ShowSchoolLogin; old.PropertyChanged -= PageChanged; }
            if (e.NewValue is ShellViewModel current) { current.ProfileRequested += ShowProfile; current.SchoolLoginRequested += ShowSchoolLogin; current.PropertyChanged += PageChanged; }
        };
    }
    private bool _autoOpened;
    private void TryAutoOpenSchool()
    {
        if (!_autoOpened && DataContext is ShellViewModel { IsConnecting: false, HasPage: true } && SchoolSessionCredentials.TryGet(out _,out _)) { _autoOpened = true; if(SchoolSessionCredentials.TryGet(out var account,out _)&&SchoolSnapshot.Load(account) is null)ShowSchoolLogin(this,EventArgs.Empty); }
    }
    private SchoolSyncPage? _schoolPage;
    private void ShowSchoolLogin(object? sender, EventArgs e)
    {
        if(SchoolSessionCredentials.IsLocalTest)return;
        if(_schoolPage is null){
            _schoolPage=new SchoolSyncPage();
            _schoolPage.VerificationRequired+=(_,_)=>{SchoolBackgroundHost.Content=null;_schoolPage.Width=double.NaN;_schoolPage.Height=double.NaN;_schoolPage.HorizontalAlignment=HorizontalAlignment.Stretch;_schoolPage.VerticalAlignment=VerticalAlignment.Stretch;ProfileHost.Content=_schoolPage;ProfileHost.Visibility=Visibility.Visible;_schoolPage.SetVerificationVisible(true);};
            _schoolPage.SyncCompleted+=async(_,_)=>{
                if(DataContext is ShellViewModel shell){
                    try{CloseSchoolPage(this,EventArgs.Empty);await shell.RefreshAllAsync();}
                    catch{ /* Retain the saved snapshot; the next global refresh can retry. */ }
                }
            };
        }
        if(!ReferenceEquals(ProfileHost.Content,_schoolPage)){
            _schoolPage.SetVerificationVisible(false);_schoolPage.Width=1200;_schoolPage.Height=850;
            _schoolPage.HorizontalAlignment=HorizontalAlignment.Left;_schoolPage.VerticalAlignment=VerticalAlignment.Top;
            SchoolBackgroundHost.Content=_schoolPage;
        }
    }
    private async void RefreshSchool_Click(object sender,RoutedEventArgs e)
    {
        if(SchoolSessionCredentials.IsLocalTest){if(DataContext is ShellViewModel testShell)await testShell.RefreshAllAsync();return;}
        if(!SchoolSessionCredentials.TryGet(out _,out _))return;
        var existed=_schoolPage is not null;ShowSchoolLogin(this,EventArgs.Empty);
        if(existed)await _schoolPage!.SynchronizeAsync();
    }
    private void CloseSchoolPage(object? sender,EventArgs e)
    {
        if(ReferenceEquals(ProfileHost.Content,_schoolPage)){
            ProfileHost.Content=null;ProfileHost.Visibility=Visibility.Collapsed;
            ShowSchoolLogin(this,EventArgs.Empty);
        }
    }
    protected override void OnClosed(EventArgs e) { _schoolPage?.Dispose();base.OnClosed(e); }
    private void PageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.IsConnecting)) TryAutoOpenSchool();
        if (e.PropertyName == nameof(ShellViewModel.CurrentPage)) { ProfileHost.Visibility = Visibility.Collapsed; ProfileHost.Content = null; }
    }
    private void ShowProfile(object? sender, EventArgs e) => Profile_Click(this, new RoutedEventArgs());
    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    private void CloseWindow_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);
}





