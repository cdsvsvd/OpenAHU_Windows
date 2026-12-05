using Microsoft.EntityFrameworkCore;
using OpenAHU.Contracts.Dtos;
using OpenAHU.Contracts.Local;
using OpenAHU.Application;
using System.Globalization;
using System.Security.Cryptography;

namespace OpenAHU.Infrastructure;

/// <summary>SQL-backed virtual partner, isolated from all real sharing identities.</summary>
public static class TestSharingStore
{
    private const string Partner = "test-virtual-partner";
    public sealed record State(string Code, bool Allowed, bool Bound);
    public sealed record Schedule(CourseDto[] Courses, DateOnly StartDate, string TermName);
    public static async Task InitializeAsync(CampusDbContext db, CancellationToken ct)
    {
        if(await db.AppSettings.AnyAsync(s=>s.SettingKey=="test_sharing_seed_v1",ct))return;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        db.Students.Add(new Student{Id=Partner,DisplayName="虚拟同学（情侣模式测试）",College="文学院（测试）",Major="汉语言文学（测试）",GradeYear=2024,CreatedAtUtc="2026-12-05T00:00:00Z"});
        string[] names=["中国古代文学", "现代汉语", "外国文学选读", "文学概论", "中国文化专题", "大学英语拓展", "创意写作实践", "文学作品研读"];
        int[] days=[1,2,3,4,5,6,7,2], starts=[1,8,3,6,1,8,6,1], ends=[3,10,5,7,3,10,7,3];
        for(var i=0;i<names.Length;i++)db.Courses.Add(new Course{Id="test-partner-course-"+i,TermId="test-term-2026-2027-1",CourseCode=$"PARTNER{i+1:00}",Name=names[i],Teacher=$"虚拟教师{i+1}",Location=$"龙河校区 测试文科楼{301+i}",DayOfWeek=days[i],StartSection=starts[i],EndSection=ends[i],Weeks=Enumerable.Range(1,18).Where(w=>i!=4||w%2==0).Select(w=>new CourseWeek{WeekNumber=w}).ToList(),Enrollments=[new Enrollment{StudentId=Partner}]});
        var code=RandomNumberGenerator.GetInt32(1000000,10000000).ToString(CultureInfo.InvariantCulture);
        while(code=="1234567")code=RandomNumberGenerator.GetInt32(1000000,10000000).ToString(CultureInfo.InvariantCulture);
        db.AppSettings.AddRange(new AppSetting{SettingKey="test_sharing_code",SettingValue=code},new AppSetting{SettingKey="test_sharing_allowed",SettingValue="true"},new AppSetting{SettingKey="test_sharing_bound",SettingValue="false"},new AppSetting{SettingKey="test_sharing_seed_v1",SettingValue="v1"});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public static async Task<State> GetAsync(CampusDbContext db,CancellationToken ct)
    {
        var values=await db.AppSettings.AsNoTracking().Where(s=>s.SettingKey.StartsWith("test_sharing_")).ToDictionaryAsync(s=>s.SettingKey,s=>s.SettingValue,ct);
        return new(values["test_sharing_code"],values["test_sharing_allowed"]=="true",values["test_sharing_bound"]=="true");
    }
    public static async Task<State> PublishAsync(CampusDbContext db,bool allowed,CancellationToken ct){await db.AppSettings.Where(s=>s.SettingKey=="test_sharing_allowed").ExecuteUpdateAsync(x=>x.SetProperty(s=>s.SettingValue,allowed?"true":"false"),ct);return await GetAsync(db,ct);}
    public static async Task<Schedule> BindAsync(CampusDbContext db,string code,bool restore,CancellationToken ct)
    {
        var state=await GetAsync(db,ct);
        if(code!="1234567")throw new CampusException(CampusErrorKind.InvalidRequest,"演示模式请输入虚拟对方的安全码1234567。");
        if(!state.Allowed)throw new CampusException(CampusErrorKind.Conflict,"请先开启允许对方访问课表。");
        if(restore&&!state.Bound)throw new CampusException(CampusErrorKind.Conflict,"演示绑定已解除，请重新绑定。");
        await db.AppSettings.Where(s=>s.SettingKey=="test_sharing_bound").ExecuteUpdateAsync(x=>x.SetProperty(s=>s.SettingValue,"true"),ct);
        var courses=await db.Courses.AsNoTracking().Include(c=>c.Weeks).Where(c=>c.Enrollments.Any(e=>e.StudentId==Partner)).ToListAsync(ct);
        var term=await db.Terms.SingleAsync(t=>t.Id=="test-term-2026-2027-1",ct);
        return new(courses.Select(c=>new CourseDto(c.Id,c.Name,c.Teacher,c.Location,(DayOfWeek)(c.DayOfWeek%7),c.StartSection,c.EndSection,c.Weeks.Select(w=>w.WeekNumber).Order().ToArray(),c.TermId)).ToArray(),DateOnly.ParseExact(term.StartDate,"yyyy-MM-dd",CultureInfo.InvariantCulture),term.Name);
    }
    public static async Task UnbindAsync(CampusDbContext db,CancellationToken ct)=>await db.AppSettings.Where(s=>s.SettingKey=="test_sharing_bound").ExecuteUpdateAsync(x=>x.SetProperty(s=>s.SettingValue,"false"),ct);
}
