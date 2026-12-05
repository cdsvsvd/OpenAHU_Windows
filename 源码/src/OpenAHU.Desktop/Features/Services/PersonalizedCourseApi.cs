using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenAHU.Contracts.Dtos;
using OpenAHU.Contracts.Local;
using OpenAHU.Desktop.Features.Timetable;

namespace OpenAHU.Desktop.Features.Services;

public interface ICourseAppearanceApi
{
    string? GetColor(CourseDto course);
    Task SetColorAsync(CourseDto course,string key,CancellationToken ct);
}

public sealed record CourseTypography(double Size=13,string Color="#163B55");
public interface ICourseTypographyApi{
 CourseTypography GetTypography(CourseDto course);
 Task SetTypographyAsync(CourseDto course,CourseTypography style,CancellationToken ct);
}

/// <summary>Personal timetable edits are stored separately from school and database records.</summary>
public sealed class PersonalizedCourseApi : IFeatureApi,IGradeSummarySource,ICourseAppearanceApi,ICourseTypographyApi,IDisposable
{
    public bool IsDemoSummary => _inner is IGradeSummarySource{IsDemoSummary:true};
    private readonly IFeatureApi _inner;
    private readonly string _path;
    private readonly SemaphoreSlim _writes=new(1,1);
    private readonly Dictionary<string,CourseDto> _bases=new(StringComparer.Ordinal);
    private State _state;
    private sealed record State(Dictionary<string,string> Colors,Dictionary<string,CourseDto> Overrides,Dictionary<string,CourseTypography>? Typography=null);
    public PersonalizedCourseApi(IFeatureApi inner,string account,string? path=null){
        _inner=inner;
        _path=path??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","Personalization","courses-"+Hash(account)[..16]+".json");
        try{_state=JsonSerializer.Deserialize<State>(File.ReadAllText(_path))??new([],[]);}
        catch(FileNotFoundException){_state=new([],[]);}catch(DirectoryNotFoundException){_state=new([],[]);}
    }
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string LessonId(CourseDto c)=>c.Id.StartsWith("school-",StringComparison.Ordinal)?string.Join("-",c.Id.Split('-').Take(2)):c.Id;
    private static string EditKey(CourseDto c)=>Hash(JsonSerializer.Serialize(new{c.TermId,Lesson=LessonId(c),c.Name,c.DayOfWeek,c.StartSection,c.EndSection,c.Location,c.Teacher,Weeks=c.WeekNumbers.Order().ToArray()}));
    private static string PresentationId(CourseDto c)=>c.Id.StartsWith("school-",StringComparison.Ordinal)?LessonId(c)+"-"+EditKey(c)[..12]:c.Id;
    private static string ColorKey(CourseDto c)=>c.Id.StartsWith("local-",StringComparison.Ordinal)?c.Id:Hash(c.TermId+"|"+LessonId(c)+"|"+c.Name);
    private CourseDto Base(CourseDto c)=>_bases.GetValueOrDefault(c.Id)??c;
    public string? GetColor(CourseDto course)=>_state.Colors.GetValueOrDefault(ColorKey(Base(course)));
    public Task SetColorAsync(CourseDto course,string key,CancellationToken ct){
        if(!CoursePalette.Choices.Any(c=>c.Key==key))throw new FeatureDataException("请选择有效的课程颜色。");
        var id=ColorKey(Base(course));return PersistAsync(state=>{var colors=new Dictionary<string,string>(state.Colors){[id]=key};return state with{Colors=colors};},ct);
    }
    public CourseTypography GetTypography(CourseDto course)=>_state.Typography?.GetValueOrDefault(ColorKey(Base(course)))??new();
    public Task SetTypographyAsync(CourseDto course,CourseTypography style,CancellationToken ct){
        if(style.Size<10||style.Size>22||!System.Text.RegularExpressions.Regex.IsMatch(style.Color,@"^#[0-9a-fA-F]{6}$"))throw new FeatureDataException("请选择有效的字号和文字颜色。");
        var id=ColorKey(Base(course));return PersistAsync(state=>state with{Typography=new Dictionary<string,CourseTypography>(state.Typography??[]){[id]=style}},ct);
    }
    private async Task PersistAsync(Func<State,State> update,CancellationToken ct){
        await _writes.WaitAsync(ct);string? temp=null;
        try{var next=update(_state);Directory.CreateDirectory(Path.GetDirectoryName(_path)!);temp=_path+".tmp-"+Guid.NewGuid().ToString("N");await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(next),ct);File.Move(temp,_path,true);_state=next;}
        finally{if(temp is not null&&File.Exists(temp))File.Delete(temp);_writes.Release();}
    }
    public async Task<CourseDto[]> GetCoursesAsync(string termId,CancellationToken ct){
        var source=await _inner.GetCoursesAsync(termId,ct);
        foreach(var course in source)_bases[PresentationId(course)]=course;
        return source.Select(c=>!c.Id.StartsWith("local-",StringComparison.Ordinal)&&_state.Overrides.TryGetValue(EditKey(c),out var edited)?edited with{Id=PresentationId(c),TermId=c.TermId}:c with{Id=PresentationId(c)}).ToArray();
    }
    public async Task<CourseDto> UpdateCourseAsync(string id,CourseUpsertRequest r,CancellationToken ct){
        if(id.StartsWith("local-",StringComparison.Ordinal))return await _inner.UpdateCourseAsync(id,r,ct);
        var term=(await _inner.GetTermsAsync(ct)).FirstOrDefault(t=>t.Id==r.TermId)??throw new FeatureDataException("所属学期无效。");
        if(string.IsNullOrWhiteSpace(r.Name)||r.Name.Length>120||r.Teacher.Length>100||r.Location.Length>150||!Enum.IsDefined(r.DayOfWeek)||r.StartSection<1||r.EndSection>13||r.StartSection>r.EndSection||r.WeekNumbers.Count==0||r.WeekNumbers.Any(w=>w<1||w>term.WeekCount))throw new FeatureDataException("课程内容或上课时间无效。");
        var original=(await _inner.GetCoursesAsync(r.TermId,ct)).FirstOrDefault(c=>PresentationId(c)==id)??throw new FeatureDataException("课程已更新，请刷新后重新选择。");
        _bases[id]=original;
        var edited=new CourseDto(id,r.Name.Trim(),r.Teacher.Trim(),r.Location.Trim(),r.DayOfWeek,r.StartSection,r.EndSection,r.WeekNumbers.Distinct().Order().ToArray(),r.TermId);
        await PersistAsync(state=>{var overrides=new Dictionary<string,CourseDto>(state.Overrides){[EditKey(original)]=edited};return state with{Overrides=overrides};},ct);
        return edited;
    }
    public Task<StudentProfileDto> GetProfileAsync(CancellationToken ct)=>_inner.GetProfileAsync(ct);
    public Task<HealthDto> GetHealthAsync(CancellationToken ct)=>_inner.GetHealthAsync(ct);
    public Task<DataStatusDto> GetDataStatusAsync(CancellationToken ct)=>_inner.GetDataStatusAsync(ct);
    public Task<TermDto[]> GetTermsAsync(CancellationToken ct)=>_inner.GetTermsAsync(ct);
    public Task<GradeDto[]> GetGradesAsync(string termId,CancellationToken ct)=>_inner.GetGradesAsync(termId,ct);
    public Task<ExamDto[]> GetExamsAsync(string termId,CancellationToken ct)=>_inner.GetExamsAsync(termId,ct);
    public Task<LinkDto[]> GetLinksAsync(CancellationToken ct)=>_inner.GetLinksAsync(ct);
    public Task<GradeSummaryDto?> GetGradeSummaryAsync(string termId,CancellationToken ct)=>_inner is IGradeSummarySource source?source.GetGradeSummaryAsync(termId,ct):Task.FromResult<GradeSummaryDto?>(null);
    public Task<CourseDto> CreateCourseAsync(CourseUpsertRequest request,CancellationToken ct)=>_inner.CreateCourseAsync(request,ct);
    public void Dispose(){(_inner as IDisposable)?.Dispose();_writes.Dispose();}
}

