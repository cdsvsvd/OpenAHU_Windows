using System.Windows;
using System.Windows.Input;

namespace OpenAHU.Desktop;

public partial class LoginWindow : Window
{
    private bool _loggingIn;
    private CancellationTokenSource? _loginCancellation;
    private bool _revealed,_syncing;
    private bool _restoring=true;
    private readonly string? _rememberPath;
    private readonly System.Windows.Threading.DispatcherTimer _rememberDelay=new(){Interval=TimeSpan.FromMilliseconds(450)};
    public LoginWindow():this(null){}
    internal LoginWindow(string? rememberPath){_rememberPath=rememberPath;InitializeComponent();var saved=Shell.SavedLogin.LoadPreference(rememberPath);if(saved.Remember){UsernameBox.Text=saved.Account;PasswordInput.Password=saved.Password??"";RememberPassword.IsChecked=true;}_restoring=false;_rememberDelay.Tick+=(_,_)=>SaveRememberPreference();Closed+=(_,_)=>{SaveRememberPreference();_rememberDelay.Stop();};UpdateHints();}
    private void SaveRememberPreference(){_rememberDelay.Stop();if(_restoring||RememberPassword is null||UsernameBox is null||PasswordInput is null)return;try{Shell.SavedLogin.WritePreference(RememberPassword.IsChecked==true,UsernameBox.Text.Trim(),PasswordInput.Password,_rememberPath);}catch{if(IsVisible){ErrorMessage.Text="无法保存记住密码，请检查本机写入权限。";ErrorMessage.Visibility=Visibility.Visible;}}}
    private void Remember_Checked(object sender,RoutedEventArgs e){if(!_restoring)SaveRememberPreference();}
    private void Remember_Unchecked(object sender,RoutedEventArgs e){if(_restoring)return;SaveRememberPreference();if(_rememberPath is null)try{Shell.SavedLogin.ForgetPassword();}catch{}}
    private void Eye_Click(object sender,RoutedEventArgs e){_revealed=!_revealed;VisiblePassword.Text=PasswordInput.Password;VisiblePassword.Visibility=_revealed?Visibility.Visible:Visibility.Collapsed;PasswordInput.Visibility=_revealed?Visibility.Collapsed:Visibility.Visible;EyeSlash.Visibility=_revealed?Visibility.Collapsed:Visibility.Visible;EyeButton.ToolTip=_revealed?"隐藏密码":"显示密码";System.Windows.Automation.AutomationProperties.SetName(EyeButton,_revealed?"隐藏密码":"显示密码");}
    private void VisiblePassword_Changed(object sender,System.Windows.Controls.TextChangedEventArgs e){if(_syncing||!_revealed)return;_syncing=true;PasswordInput.Password=VisiblePassword.Text;_syncing=false;}
    private void FinishLogin(string name,string password){SaveRememberPreference();Shell.SavedLogin.Save(name,password,RememberPassword.IsChecked==true);Shell.SchoolSessionCredentials.Set(name,password);Shell.AccountAvatar.Current.UseAccount(name,Shell.SchoolSnapshot.Load(name)?.Profile.Gender);DialogResult=true;}

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        if (_loggingIn) return;
        var name=UsernameBox.Text.Trim(); var password=PasswordInput.Password;
        if(name.Length==0||password.Length==0)return;
        if(OpenAHU.Contracts.Local.LocalTestAccount.IsAccount(name)){
            if(!OpenAHU.Contracts.Local.LocalTestAccount.Matches(name,password)){
                ErrorMessage.Text="测试账号密码错误，请重新输入。";ErrorMessage.Visibility=Visibility.Visible;return;
            }
            FinishLogin(OpenAHU.Contracts.Local.LocalTestAccount.Account,password);return;
        }
        if(Shell.SavedLogin.Matches(name,password)&&Shell.SchoolSnapshot.Load(name) is not null){FinishLogin(name,password);return;}
        _loggingIn=true;_loginCancellation=new CancellationTokenSource();
        var original=Content;
        var host=new System.Windows.Controls.Grid();
        host.SizeChanged+=(_,_)=>host.Clip=new System.Windows.Media.RectangleGeometry(new Rect(0,0,host.ActualWidth,host.ActualHeight),20,20);
        var progress=new System.Windows.Controls.ProgressBar{Minimum=0,Maximum=100,Value=3,Height=7,Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(25,151,180)),Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(223,237,246)),BorderThickness=new Thickness(0)};
        var progressText=new System.Windows.Controls.TextBlock{Text="连接学校 · 3%",FontSize=14,Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(54,102,130)),Margin=new Thickness(0,0,0,14)};
        var progressPanel=new System.Windows.Controls.StackPanel();progressPanel.Children.Add(progressText);progressPanel.Children.Add(progress);
        var status=new System.Windows.Controls.Border{Background=System.Windows.Media.Brushes.White,CornerRadius=new CornerRadius(16),Padding=new Thickness(24),Width=320,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0),Child=progressPanel};
        Shell.SchoolSessionCredentials.Set(name,password);
        var page=new Shell.SchoolSyncPage(forceAuthentication:true);
        page.ProgressChanged+=(percent,label)=>{progress.Value=percent;progressText.Text=$"{label} · {percent}%";};
        Content=null;
        if(original is UIElement form){form.IsEnabled=false;form.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=9};host.Children.Add(form);}
        page.Width=1000;page.Height=850;page.HorizontalAlignment=HorizontalAlignment.Left;page.VerticalAlignment=VerticalAlignment.Top;host.ClipToBounds=true;
        host.Children.Insert(0,page);
        host.Children.Add(new System.Windows.Controls.Border{Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(140,245,250,254)),CornerRadius=new CornerRadius(20)});host.Children.Add(status);
        var cancel=new System.Windows.Controls.Button{Content="×",Width=36,Height=36,FontSize=26,Background=System.Windows.Media.Brushes.Transparent,Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0,101,164)),BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,16,16,0),Cursor=Cursors.Hand,ToolTip="中止加载并保留进度"};cancel.Click+=(_,_)=>_loginCancellation?.Cancel();host.Children.Add(cancel);
        var completion=new TaskCompletionSource<bool>();string? failure=null;page.Failed+=message=>{failure=message;completion.TrySetResult(false);};
        Window? verification=null;
        page.VerificationRequired+=(_,_)=>{
            if(verification is not null){verification.Activate();return;}
            host.Children.Remove(page);page.Width=double.NaN;page.Height=double.NaN;page.HorizontalAlignment=HorizontalAlignment.Stretch;page.VerticalAlignment=VerticalAlignment.Stretch;
            var layout=new System.Windows.Controls.DockPanel();var tools=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal,Margin=new Thickness(16)};
            var hint=new System.Windows.Controls.TextBlock{Text="请本人完成学校验证码或二次认证，完成后点击继续同步。",TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
            var resume=new System.Windows.Controls.Button{Content="继续同步",Padding=new Thickness(18,10,18,10),Margin=new Thickness(12,0,0,0),Background=System.Windows.Media.Brushes.Teal,Foreground=System.Windows.Media.Brushes.White};
            tools.Children.Add(hint);tools.Children.Add(resume);System.Windows.Controls.DockPanel.SetDock(tools,System.Windows.Controls.Dock.Top);layout.Children.Add(tools);layout.Children.Add(page);
            verification=new Window{Owner=this,Title="完成学校身份验证",Width=1100,Height=820,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=layout};
            resume.Click+=(_,_)=>page.ContinueAfterVerification();verification.Closed+=(_,_)=>{layout.Children.Remove(page);verification=null;if(!completion.Task.IsCompleted)_loginCancellation?.Cancel();};
            page.SetVerificationVisible(true);verification.Show();
        };
        _ = completion.Task.ContinueWith(_=>Dispatcher.InvokeAsync(()=>{if(verification is not null){verification.Content=null;verification.Close();}}),TaskScheduler.Default);
        page.SyncCompleted+=(_,_)=>completion.TrySetResult(Shell.SchoolSnapshot.Load(name)?.Profile.Account==name);
        Shell.SchoolSessionCredentials.Set(name,password);
        Content=host;
        try {
            var finished=await Task.WhenAny(completion.Task,Task.Delay(TimeSpan.FromMinutes(10),_loginCancellation.Token));
            if(!_loginCancellation.IsCancellationRequested&&finished==completion.Task&&await completion.Task){FinishLogin(name,password);return;}
            Shell.SchoolSessionCredentials.Clear();
            host.Children.Clear();Content=original;if(original is UIElement restored) {restored.IsEnabled=true;restored.Effect=null;restored.Visibility=Visibility.Visible;} ErrorMessage.Text=_loginCancellation.IsCancellationRequested?"加载已中止，已保存进度，下次可继续。":failure??"学校连接超时，已保存进度，请重试。";ErrorMessage.Visibility=Visibility.Visible;
        } finally { if(verification is not null){verification.Content=null;verification.Close();} page.Dispose();_loginCancellation.Dispose();_loginCancellation=null;_loggingIn=false; }
    }

    private void Input_Changed(object sender, RoutedEventArgs e)
    {
        if (ErrorMessage is not null) ErrorMessage.Visibility = Visibility.Collapsed;
        if(!_syncing&&_revealed&&VisiblePassword is not null)VisiblePassword.Text=PasswordInput.Password;
        if(!_restoring&&RememberPassword?.IsChecked==true){_rememberDelay.Stop();_rememberDelay.Start();}
        UpdateHints();
    }

    private void Input_FocusChanged(object sender, RoutedEventArgs e) => UpdateHints();

    private void UpdateHints()
    {
        if (UsernameHint is not null && UsernameBox is not null)
            UsernameHint.Visibility = UsernameBox.Text.Length == 0 && !UsernameBox.IsKeyboardFocusWithin
                ? Visibility.Visible : Visibility.Collapsed;
        if (PasswordHint is not null && PasswordInput is not null)
            PasswordHint.Visibility = PasswordInput.Password.Length == 0 && !PasswordInput.IsKeyboardFocusWithin
                ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Login_Click(sender, e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) return;
        DragMove();
    }
}

