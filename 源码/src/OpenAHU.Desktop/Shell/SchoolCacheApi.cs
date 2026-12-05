using System.IO;
using System.Text.Json;
using OpenAHU.Contracts.Dtos;
using OpenAHU.Contracts.Local;
using OpenAHU.Desktop.Features.Services;

namespace OpenAHU.Desktop.Shell;

public sealed class SchoolCacheApi(IFeatureApi local,string account) : IFeatureApi,IGradeSummarySource,IDisposable
{
    private SchoolSnapshot? Snapshot=>SchoolSnapshot.Load(account);
    private string LocalPath=>Path.Combine(SchoolSnapshot.Folder,"local-courses-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(account)))[..16]+".json");
    private readonly SemaphoreSlim _writes=new(1,1);
    private CourseDto[] LocalCourses(){try{return JsonSerializer.Deserialize<CourseDto[]>(File.ReadAllText(LocalPath))??[];}catch(FileNotFoundException){return [];}catch(DirectoryNotFoundException){return [];}}
    public Task<StudentProfileDto> GetProfileAsync(CancellationToken ct)=>Snapshot is {} s?Task.FromResult(s.Profile):local.GetProfileAsync(ct);
    public Task<DataStatusDto> GetDataStatusAsync(CancellationToken ct)=>Snapshot is {} s?Task.FromResult(new DataStatusDto("SchoolWebCache",false,s.UpdatedAt,s.PendingSections.Contains("grades")?"已同步其他资料；学校成绩页异常，成绩待同步，可稍后刷新补齐。":"学校教务网页同步数据；本地保存")):local.GetDataStatusAsync(ct);
    public Task<HealthDto> GetHealthAsync(CancellationToken ct)=>local.GetHealthAsync(ct);
    public Task<TermDto[]> GetTermsAsync(CancellationToken ct)=>Snapshot is {} s?Task.FromResult(s.Terms):local.GetTermsAsync(ct);
    public Task<CourseDto[]> GetCoursesAsync(string termId,CancellationToken ct){
        if(Snapshot is not {} s)return local.GetCoursesAsync(termId,ct);
        if(termId!=s.CurrentTerm)throw new FeatureDataException("此学期的历史课表尚未同步，请选择当前学期；历史成绩可在成绩查询中查看。");
        return Task.FromResult(s.Courses.Concat(LocalCourses()).Where(c=>c.TermId==termId).ToArray());
    }
    public Task<GradeDto[]> GetGradesAsync(string termId,CancellationToken ct){if(Snapshot is {} pending&&pending.PendingSections.Contains("grades")&&pending.Grades.Length==0)throw new FeatureDataException("学校成绩页面暂不可用，成绩尚未同步。请待学校恢复后点击右上角“刷新全部”。");return Snapshot is {} s?Task.FromResult(s.Grades.Where(g=>termId=="school-all"||g.TermId==termId).Select(g=>g with{TermName=s.Terms.FirstOrDefault(t=>t.Id==g.TermId)?.Name}).OrderByDescending(g=>s.Terms.FirstOrDefault(t=>t.Id==g.TermId)?.StartDate).ThenBy(g=>g.CourseName,StringComparer.CurrentCulture).ToArray()):local.GetGradesAsync(termId,ct);}
    public Task<ExamDto[]> GetExamsAsync(string termId,CancellationToken ct)=>Snapshot is {} s?Task.FromResult(s.Exams.Where(e=>e.TermId==termId).ToArray()):local.GetExamsAsync(termId,ct);
    public Task<GradeSummaryDto?> GetGradeSummaryAsync(string termId,CancellationToken ct)=>Task.FromResult(Snapshot?.GradeSummaries.FirstOrDefault(s=>s.TermId==termId));
    public Task<LinkDto[]> GetLinksAsync(CancellationToken ct)=>local.GetLinksAsync(ct);
    public Task<CourseDto> CreateCourseAsync(CourseUpsertRequest request,CancellationToken ct)=>Snapshot is {} s?WriteAsync(s,"local-"+Guid.NewGuid().ToString("N"),request,false,ct):local.CreateCourseAsync(request,ct);
    public Task<CourseDto> UpdateCourseAsync(string id,CourseUpsertRequest request,CancellationToken ct)=>Snapshot is {} s?WriteAsync(s,id,request,true,ct):local.UpdateCourseAsync(id,request,ct);
    private async Task<CourseDto> WriteAsync(SchoolSnapshot s,string id,CourseUpsertRequest r,bool update,CancellationToken ct){
        var term=s.Terms.FirstOrDefault(t=>t.Id==r.TermId)??throw new FeatureDataException("所属学期无效");
        if(!id.StartsWith("local-",StringComparison.Ordinal)||string.IsNullOrWhiteSpace(r.Name)||r.Name.Length>200||r.StartSection<1||r.EndSection>13||r.EndSection<r.StartSection||(int)r.DayOfWeek is <0 or >6||r.WeekNumbers.Count==0||r.WeekNumbers.Any(w=>w<1||w>term.WeekCount))throw new FeatureDataException("课程名称、节次或周次无效；学校课程不能修改。");
        await _writes.WaitAsync(ct);try{
            var values=LocalCourses().ToList();var index=values.FindIndex(c=>c.Id==id);
            if(update&&index<0)throw new FeatureDataException("本地课程已不存在");
            var value=new CourseDto(id,r.Name.Trim(),r.Teacher,r.Location,r.DayOfWeek,r.StartSection,r.EndSection,r.WeekNumbers.Distinct().Order().ToArray(),r.TermId);
            if(update)values[index]=value;else values.Add(value);
            Directory.CreateDirectory(SchoolSnapshot.Folder);var temp=LocalPath+".tmp";await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(values),ct);File.Move(temp,LocalPath,true);return value;
        }finally{_writes.Release();}
    }
    public void Dispose(){(local as IDisposable)?.Dispose();_writes.Dispose();}
}



