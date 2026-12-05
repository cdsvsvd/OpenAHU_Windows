using System.Windows;
using OpenAHU.Desktop.Shell;

namespace OpenAHU.Desktop;

public partial class App : Application
{
    private BackendProcessHost? _backend;
    private ShellViewModel? _shell;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShowLogin();
    }

    private void ShowLogin()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        SchoolSessionCredentials.Clear();
        var login = new LoginWindow();
        if (login.ShowDialog() != true)
        {
            Shutdown();
            return;
        }
        _backend = new BackendProcessHost();
        _shell = new ShellViewModel(_backend);
        var window = new MainWindow { DataContext = _shell };
        window.LogoutRequested += Logout;
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
        _initialization = InitializeAsync();
    }

    private Task _initialization = Task.CompletedTask;
    private bool _loggingOut;
    private async void Logout(object? sender, EventArgs e)
    {
        if (_loggingOut || sender is not MainWindow window) return;
        _loggingOut = true;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        window.IsEnabled = false;
        try
        {
            await _initialization;
            if (_shell is not null) await _shell.ShutdownAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(window, "退出时服务清理未完成：" + ex.Message, "退出登录");
        }
        finally
        {
            _shell = null;
            _backend = null;
            window.Close();
            _loggingOut = false;
            ShowLogin();
        }
    }

    private async Task InitializeAsync()
    {
        try
        {
            if (_shell is not null)
            {
                await _shell.InitializeAsync();
            }
        }
        catch (Exception ex)
        {
            _shell?.SetStartupFailure(ex);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SchoolSessionCredentials.Clear();
        try
        {
            _shell?.ShutdownAsync().GetAwaiter().GetResult();
        }
        finally
        {
            base.OnExit(e);
        }
    }
}
