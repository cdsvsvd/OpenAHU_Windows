using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OpenAHU.Contracts.Local;
using OpenAHU.Desktop;
using OpenAHU.Desktop.Shell;
using OpenAHU.Desktop.Features.Grades;
using OpenAHU.Desktop.Features.Timetable;
using OpenAHU.Desktop.Features.Resources;

internal static class Program
{
    private static int _checks;
    private static void Check(bool condition,string message){if(!condition)throw new Exception(message);Console.WriteLine("PASS: "+message);_checks++;}
    private static async Task<object> Call(object target,string name,params object[] args){var task=(Task)target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(target,args)!;await task;return task.GetType().GetProperty("Result")?.GetValue(task)??new object();}
    [STAThread]
    public static int Main()
    {
        var app=new System.Windows.Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/OpenAHU.Desktop;component/Themes/Theme.xaml",UriKind.Relative)});
        int exit=1;
        app.Dispatcher.BeginInvoke(async()=>{
            BackendProcessHost? backend=null;ShellViewModel? shell=null;IDisposable? sharing=null;
            try{
                Check(LocalTestAccount.Matches("Y12345678","123456"),"Correct local test credentials accepted");
                Check(!LocalTestAccount.Matches("Y12345678","wrong")&&!LocalTestAccount.IsAccount("Y12345679"),"Wrong password and other accounts do not get test login");
                var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"OpenAHU-login-test-"+Guid.NewGuid().ToString("N")+".json");
                var login=(LoginWindow)Activator.CreateInstance(typeof(LoginWindow),BindingFlags.Instance|BindingFlags.NonPublic,null,[path],null)!;
                ((TextBox)login.FindName("UsernameBox")).Text="Y12345678";
                ((PasswordBox)login.FindName("PasswordInput")).Password="wrong";
                typeof(LoginWindow).GetMethod("Login_Click",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(login,[login,new RoutedEventArgs()]);
                Check(((TextBlock)login.FindName("ErrorMessage")).Text.Contains("测试账号密码错误"),"Login window rejects wrong local password without school connection");
                login.Close();
                SchoolSessionCredentials.Set(LocalTestAccount.Account,"123456");
                backend=new BackendProcessHost();shell=new ShellViewModel(backend);
                await shell.InitializeAsync();
                Check(shell.HasPage&&shell.Profile?.Account==LocalTestAccount.Account,"Client initializes home from local SQL Server"+(shell.HasPage?"":" — "+shell.StartupError));
                Check(shell.DatabaseStatus.Contains("SQL Server"),"Client displays SQL Server connection");
                Check(shell.NavigationItems.Count==7,"Home, timetable, grades, exams, resources, links and program pages registered");
                var grades=(GradesViewModel)shell.NavigationItems.Single(p=>p.Key=="grades").Page.ViewModel;
                await grades.RefreshAsync();
                Check(grades.Error==""&&grades.Items.Length==42,"Grades page displays all terms and 42 entries");
                Check(grades.StatisticsText.StartsWith("测试数据统计"),"Fictional statistics are labelled correctly");
                var resources=(ResourceViewModel)shell.NavigationItems.Single(p=>p.Key=="resources").Page.ViewModel;
                await resources.RefreshAsync();Check(resources.Error==""&&resources.Items.Count(x=>x.IsFolder)>=3,"Test resource folders initialized");
                var snapshot=SchoolSnapshot.Load(LocalTestAccount.Account)!;
                Check(snapshot.AdditionalPages.Any(p=>p.Key.EndsWith(":tables")&&p.Value.Contains("TEST")),"Program report includes SQL course detail table");
                var type=typeof(App).Assembly.GetType("OpenAHU.Desktop.Shell.ScheduleSharingClient")!;
                sharing=(IDisposable)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,[LocalTestAccount.Account],null)!;
                var state=await Call(sharing,"Register");
                var own=state.GetType().GetProperty("Code")!.GetValue(state)!.ToString()!;
                Check(own.Length==7&&own.All(char.IsAsciiDigit)&&own!="1234567","Client obtains persistent random own security code");
                var wasAllowed=(bool)state.GetType().GetProperty("Allowed")!.GetValue(state)!;
                var wasBound=(bool)state.GetType().GetProperty("Bound")!.GetValue(state)!;
                var term=snapshot.Terms.Single(t=>t.IsCurrent);
                var mine=new PartnerSchedule(snapshot.Courses.Where(c=>c.TermId==term.Id).ToArray(),term.StartDate,term.Name);
                await Call(sharing,"Publish",true,mine);
                var partner=(PartnerSchedule)await Call(sharing,"Bind","1234567");
                Check(partner.Courses.Length==8,"Actual client adapter loads eight virtual courses with 1234567");
                var timetable=(TimetableViewModel)shell.NavigationItems.Single(p=>p.Key=="timetable").Page.ViewModel;
                await timetable.RefreshAsync();timetable.ShowAllWeeks=true;
                timetable.EnableCouple(partner.Courses,partner.StartDate,true);
                Check(timetable.IsCoupleMode&&timetable.DisplayItems.Length==18,"Timetable combines ten own and eight partner courses");
                Check(timetable.DisplayItems.Where(timetable.IsPartner).All(c=>!timetable.IsMale(c)&&timetable.GetColor(c).Key=="rose"),"Male view renders virtual partner courses as female rose cards");
                timetable.EnableCouple(partner.Courses,partner.StartDate,false);
                Check(timetable.DisplayItems.Where(timetable.IsPartner).All(c=>timetable.IsMale(c)&&timetable.GetColor(c).Key=="blue"),"Female view renders virtual partner courses as male blue cards");
                timetable.DisableCouple();Check(!timetable.IsCoupleMode&&timetable.DisplayItems.Length==10,"Returning to normal mode restores own timetable");
                if(!wasBound)await Call(sharing,"Unbind");
                await Call(sharing,"Publish",wasAllowed,mine);
                Console.WriteLine($"Desktop SQL checks passed: {_checks}");exit=0;
            }catch(Exception ex){Console.WriteLine(ex);}
            finally{sharing?.Dispose();if(shell is not null)await shell.ShutdownAsync();else if(backend is not null)await backend.DisposeAsync();SchoolSessionCredentials.Clear();app.Shutdown();}
        },DispatcherPriority.Normal);
        app.Run();return exit;
    }
}
