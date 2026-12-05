using System.Collections.ObjectModel;
using System.Windows.Input;
using OpenAHU.Desktop.Features;
using OpenAHU.Desktop.Features.Common;
using OpenAHU.Desktop.Features.Services;

namespace OpenAHU.Desktop.Shell;

public sealed class NavigationItem(string key, string title, FeaturePage page) : ObservableObject
{
    public string Key => key;
    public string Title => title;
    public FeaturePage Page => page;
    private bool _selected;
    public bool IsSelected { get => _selected; set => Set(ref _selected, value); }
    public string IconKind => Key == "links" ? "links" : Key;
    public System.Windows.Media.Brush SelectionBrush
    {
        get { var colors = Key switch { "home" => ("#3288CC", "#58AAE0"), "timetable" => ("#1598AA", "#44B8BA"), "grades" => ("#1BAA9F", "#55C4B6"), "exams" => ("#8370C6", "#A293DD"), "links" => ("#3769A9", "#648BC7"), "resources" => ("#4C83B0", "#77A6CB"), _ => ("#697E9D", "#91A8BF") }; return new System.Windows.Media.LinearGradientBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colors.Item1), (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colors.Item2), 0); }
    }
    public string Icon => Key switch { "home" => "⌂", "timetable" => "▦", "grades" => "▥", "exams" => "▤", "links" => "↗", _ => "⚙" };
}

public sealed class ShellViewModel : ObservableObject
{
    private readonly BackendProcessHost _backend;
    private IFeatureApi? _api;
    private int _coupleRestoreVersion;
    private readonly System.Windows.Threading.DispatcherTimer _pairMonitor=new(){Interval=TimeSpan.FromSeconds(6)};
    private ScheduleSharingClient? _pairMonitorClient;
    private bool _pairPolling;
    private int _pairMonitorEpoch;
    private IReadOnlyList<FeaturePage> _pages = [];
    private FeaturePage? _currentPage;
    private bool _isConnecting;
    private string _serviceStatus = "正在连接";
    private string _serviceMessage = "正在启动本地服务…";
    private string _startupError = "正在启动本地服务，请稍候。";
    private string _dataSourceLabel = "数据来源：LocalSQLite";
    private string _databaseStatus = "数据库：未检查";

    public ShellViewModel(BackendProcessHost backend)
    {
        _backend = backend;
        NavigationItems = [];
        NavigateCommand = new DelegateCommand(parameter =>
        {
            if (parameter is NavigationItem item) _ = NavigateAsync(item.Page);
        }, _ => !_isConnecting && !IsRefreshing);
        RefreshAllCommand = new AsyncCommand(RefreshAllAsync, ex => ServiceMessage = PageViewModel.ErrorText(ex), () => CanRefreshAll);
        ReconnectCommand = new AsyncCommand(InitializeAsync, _ => { }, () => !IsConnecting);
    }

    public event EventHandler? ProfileRequested;
    public event EventHandler? SchoolLoginRequested;
    public ObservableCollection<NavigationItem> NavigationItems { get; }
    public FeaturePage? CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (Set(ref _currentPage, value)) { Changed(nameof(HasPage)); foreach (var item in NavigationItems) item.IsSelected = ReferenceEquals(item.Page, value); }
        }
    }
    private OpenAHU.Contracts.Dtos.StudentProfileDto? _profile;
    public OpenAHU.Contracts.Dtos.StudentProfileDto? Profile { get => _profile; private set {if(Set(ref _profile,value)&&value is not null)AccountAvatar.Current.SetGender(value.Gender);} }
    public bool HasPage => CurrentPage is not null;
    public bool IsConnecting { get => _isConnecting; private set { Set(ref _isConnecting, value); Changed(nameof(HasPage)); CommandManager.InvalidateRequerySuggested(); } }
    public string ServiceStatus { get => _serviceStatus; private set => Set(ref _serviceStatus, value); }
    public string ServiceMessage { get => _serviceMessage; private set => Set(ref _serviceMessage, value); }
    public string StartupError { get => _startupError; private set => Set(ref _startupError, value); }
    public string DataSourceLabel { get => _dataSourceLabel; private set => Set(ref _dataSourceLabel, value); }
    public string DatabaseStatus { get => _databaseStatus; private set => Set(ref _databaseStatus, value); }
    public ICommand NavigateCommand { get; }
    public AsyncCommand ReconnectCommand { get; }
    public AsyncCommand RefreshAllCommand { get; }
    private bool _isRefreshing;
    public bool IsRefreshing { get => _isRefreshing; private set { Set(ref _isRefreshing, value); CommandManager.InvalidateRequerySuggested(); } }
    public bool CanRefreshAll => !IsConnecting && !IsRefreshing && _api is not null && _pages.Count > 0 &&
        _pages.All(p => p.ViewModel.IsIdle) && !_pages.Any(p => p.ViewModel is OpenAHU.Desktop.Features.Timetable.TimetableViewModel { IsEditing: true });
    public async Task RefreshAllAsync()
    {
        if (!CanRefreshAll) return;
        IsRefreshing = true;
        ServiceMessage = "正在刷新全部页面…";
        try
        {
            var api = _api!;
            var pages = _pages.ToArray();
            if(SchoolSessionCredentials.IsLocalTest)await LocalTestData.RefreshAsync(api);
            await Task.WhenAll(pages.Select(p => p.ViewModel.RefreshAsync()));
            Profile = await api.GetProfileAsync(CancellationToken.None);
            var dataStatus=await api.GetDataStatusAsync(CancellationToken.None);
            if(!dataStatus.IsDemo){DataSourceLabel="数据来源：学校教务网页 · 本机同步缓存";DatabaseStatus="学校教务数据 · 本机已保存";}
            var health = await api.GetHealthAsync(CancellationToken.None);
            ServiceStatus = health.DatabaseReady ? "已连接" : "未就绪";
            var failed = pages.Where(p => !string.IsNullOrEmpty(p.ViewModel.Error)).Select(p => p.Title).ToArray();
            ServiceMessage = failed.Length == 0 ? "全部页面已刷新" : "以下页面刷新失败：" + string.Join("、", failed);
        }
        finally { IsRefreshing = false; }
    }

    public async Task InitializeAsync()
    {
        if (IsConnecting) return;
        IsConnecting = true;
        ServiceStatus = "正在连接";
        DatabaseStatus = "数据库：检查中";
        ServiceMessage = "正在启动本地服务并检查数据库…";
        StartupError = "正在启动本地服务，请稍候。";
        try
        {
            DisposePages();
            (_api as IDisposable)?.Dispose();
            _api = await _backend.StartAsync().ConfigureAwait(true);
            if(SchoolSessionCredentials.IsLocalTest)_api=new PersonalizedCourseApi(new LocalTestApi(_api),OpenAHU.Contracts.Local.LocalTestAccount.Account);
            if(!SchoolSessionCredentials.IsLocalTest&&SchoolSessionCredentials.TryGet(out var schoolAccount,out _))_api=new PersonalizedCourseApi(new SchoolCacheApi(_api,schoolAccount),schoolAccount);
            var healthTask = _api.GetHealthAsync(CancellationToken.None);
            var statusTask = _api.GetDataStatusAsync(CancellationToken.None);
            await Task.WhenAll(healthTask, statusTask).ConfigureAwait(true);
            var health = await healthTask;
            var status = await statusTask;
            var source = status.Provider switch
            {
                "LocalSqlServer" => "SQL Server",
                "LocalSQLite" => "SQLite",
                "SchoolWebCache" => "学校教务网页",
                _ => status.Provider
            };
            if (!health.DatabaseReady)
                throw new InvalidOperationException($"{source}数据库尚未就绪，请检查本地数据库连接配置。");
            Profile = await _api.GetProfileAsync(CancellationToken.None);
            if(SchoolSessionCredentials.IsLocalTest)await LocalTestData.RefreshAsync(_api);
            _pages = FeatureCatalog.Create(_api);
            if(SchoolSessionCredentials.TryGet(out var extraAccount,out _))_pages=_pages.Concat(SchoolExtraPages.Create(_api,extraAccount)).ToArray();
            foreach (var home in _pages.Select(p => p.View).OfType<OpenAHU.Desktop.Features.Home.HomeView>())
            {
                home.NavigateRequested += key => { var page = _pages.FirstOrDefault(p => p.Key == key); if (page is not null) _ = NavigateAsync(page); };
                home.ProfileRequested += (_, _) => ProfileRequested?.Invoke(this, EventArgs.Empty);
            }
            foreach(var timetable in _pages.Select(p=>p.ViewModel).OfType<OpenAHU.Desktop.Features.Timetable.TimetableViewModel>())timetable.CoupleRequested+=(_,_)=>{_coupleRestoreVersion++;if(!SchoolSessionCredentials.TryGet(out var ownerAccount,out _))return;var dialog=new CoupleWindow(ownerAccount,Profile?.Gender){Owner=System.Windows.Application.Current.MainWindow};dialog.Unbound+=(_,_)=>{_coupleRestoreVersion++;timetable.DisableCouple();ServiceMessage="双方已解除绑定。";};if(dialog.ShowDialog()==true&&dialog.Result is {} result){_coupleRestoreVersion++;timetable.EnableCouple(result.Courses,result.StartDate,dialog.SelfMale);}};
            foreach (var settings in _pages.Select(p => p.View).OfType<OpenAHU.Desktop.Features.Settings.SettingsView>())
                settings.SchoolLoginRequested += (_, _) => SchoolLoginRequested?.Invoke(this,EventArgs.Empty);
            NavigationItems.Clear();
            foreach (var page in _pages) NavigationItems.Add(new NavigationItem(page.Key, page.Title, page));
            CurrentPage = _pages.FirstOrDefault();
            ServiceStatus = "已连接";
            DatabaseStatus = source == "SQL Server" ? "数据库：SQL Server（OpenAHU_CampusDemo）" : $"数据库：{source}";
            ServiceMessage = $"本地服务已就绪，当前使用{source}演示数据。";
            DataSourceLabel = $"数据来源：{source}"+(status.IsDemo?" · 演示数据":" · 本机同步缓存");
            if(!status.IsDemo){DatabaseStatus="学校教务数据 · 本机已保存";ServiceMessage=status.Message;}
            StartupError = "";
            if (CurrentPage is not null) await CurrentPage.ActivateAsync().ConfigureAwait(true);
            _pairMonitor.Tick-=PairMonitorTick;_pairMonitor.Tick+=PairMonitorTick;_pairMonitor.Start();
            _ = RestoreRememberedCoupleAsync();
        }
        catch (Exception ex)
        {
            CurrentPage = null;
            NavigationItems.Clear();
            ServiceStatus = "未连接";
            DatabaseStatus = "数据库：不可用";
            ServiceMessage = "本地服务未就绪，请稍后重试。";
            StartupError = ex is InvalidOperationException ? ex.Message : PageViewModel.ErrorText(ex);
        }
        finally { IsConnecting = false; }
    }

    private async void PairMonitorTick(object? sender,EventArgs e){
        if(_pairPolling||!SchoolSessionCredentials.TryGet(out var account,out _))return;
        var timetables=_pages.Select(p=>p.ViewModel).OfType<OpenAHU.Desktop.Features.Timetable.TimetableViewModel>().ToArray();
        if(!timetables.Any(t=>t.IsCoupleMode)&&CouplePreferenceStore.Load(account) is null)return;
        _pairPolling=true;var epoch=_pairMonitorEpoch;var version=_coupleRestoreVersion;
        bool Active()=>epoch==_pairMonitorEpoch&&version==_coupleRestoreVersion&&SchoolSessionCredentials.TryGet(out var current,out _)&&current==account;
        try{
            if(_pairMonitorClient is null){var client=await Task.Run(()=>new ScheduleSharingClient(account));if(!Active()){client.Dispose();return;}_pairMonitorClient=client;}
            var state=await _pairMonitorClient.GetPairStatus();if(!Active())return;
            if(!state.Bound){CouplePreferenceStore.Forget(account);_coupleRestoreVersion++;foreach(var timetable in timetables)timetable.DisableCouple();ServiceMessage="双方已解除绑定，已返回原课表并清除记住的安全码。";}
            else if(!state.Accessible){_coupleRestoreVersion++;foreach(var timetable in timetables)timetable.DisableCouple();ServiceMessage="课表访问权限已关闭，已返回原课表。";}
        }catch{ /* A temporary network failure is not evidence that the pair was revoked. */ }
        finally{if(epoch==_pairMonitorEpoch)_pairPolling=false;}
    }

    private async Task RestoreRememberedCoupleAsync(){
        if(!SchoolSessionCredentials.TryGet(out var account,out _))return;
        var preference=CouplePreferenceStore.Load(account);if(preference is null)return;
        var pages=_pages;var initial=CurrentPage;var version=++_coupleRestoreVersion;
        bool Active()=>ReferenceEquals(_pages,pages)&&version==_coupleRestoreVersion&&SchoolSessionCredentials.TryGet(out var current,out _)&&current==account;
        try{
            var snapshot=SchoolSnapshot.Load(account);if(snapshot is null)return;
            using var client=await Task.Run(()=>new ScheduleSharingClient(account));
            var state=await client.Register();if(!Active())return;
            if(!state.Bound){CouplePreferenceStore.Forget(account);ServiceMessage="原绑定已解除，未自动开启情侣模式。";return;}
            if(!state.Allowed){ServiceMessage="课表访问已关闭，未自动开启情侣模式。";return;}
            var term=snapshot.Terms.FirstOrDefault(t=>t.Id==snapshot.CurrentTerm)??snapshot.Terms.First();
            var mine=new PartnerSchedule(snapshot.Courses.Where(c=>c.TermId==term.Id).ToArray(),term.StartDate,term.Name);
            var partner=await client.Restore(preference.Code,mine);if(!Active())return;
            var page=pages.FirstOrDefault(p=>p.ViewModel is OpenAHU.Desktop.Features.Timetable.TimetableViewModel);if(page?.ViewModel is not OpenAHU.Desktop.Features.Timetable.TimetableViewModel timetable)return;
            await page.ActivateAsync();if(!Active())return;
            var male=Profile?.Gender?.Trim() is "男"?true:Profile?.Gender?.Trim() is "女"?false:preference.SelfMale;
            timetable.EnableCouple(partner.Courses,partner.StartDate,male);
            if(ReferenceEquals(CurrentPage,initial))CurrentPage=page;
            ServiceMessage="已恢复情侣课表。";
        }catch{if(Active())ServiceMessage="暂未恢复情侣课表，请检查共享服务器连接及双方访问权限；普通功能可继续使用。";}
    }

    private async Task NavigateAsync(FeaturePage page)
    {
        if (IsConnecting || IsRefreshing || !_pages.Contains(page) || ReferenceEquals(CurrentPage, page)) return;
        CurrentPage = page;
        try
        {
            await page.ActivateAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            // A page failing to load must not take down the entire shell.
            StartupError = PageViewModel.ErrorText(ex);
            ServiceMessage = "页面刷新失败，请点击页面中的刷新按钮重试。";
        }
    }

    public void SetStartupFailure(Exception ex)
    {
        ServiceStatus = "未连接";
        DatabaseStatus = "数据库：不可用";
        ServiceMessage = "本地服务未就绪，请稍后重试。";
        StartupError = PageViewModel.ErrorText(ex);
        IsConnecting = false;
    }

    public async Task ShutdownAsync()
    {
        DisposePages();
        (_api as IDisposable)?.Dispose();
        await _backend.DisposeAsync().ConfigureAwait(false);
    }

    private void DisposePages()
    {
        _pairMonitor.Stop();_pairMonitorEpoch++;_pairMonitorClient?.Dispose();_pairMonitorClient=null;_pairPolling=false;
        foreach (var page in _pages) page.Dispose();
        _pages = [];
        NavigationItems.Clear();
        CurrentPage = null;
    }

    private sealed class DelegateCommand(Action<object?> execute, Predicate<object?> canExecute) : ICommand
    {
        public bool CanExecute(object? parameter) => canExecute(parameter);
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
    }
}


