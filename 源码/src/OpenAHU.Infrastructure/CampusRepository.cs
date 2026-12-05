using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OpenAHU.Application;
using OpenAHU.Contracts.Dtos;
using OpenAHU.Contracts.Local;
using Microsoft.Extensions.Configuration;

namespace OpenAHU.Infrastructure;

/// <summary>负责所有数据库访问。API与Application均不执行SQL。</summary>
public sealed class CampusRepository : ICampusRepository
{
    private readonly CampusDbContext _db;
    private readonly string? _studentId;
    public CampusRepository(CampusDbContext db, IConfiguration? configuration = null)
    {
        _db = db;
        var selected = configuration?["OpenAHU:ActiveStudentId"];
        _studentId = string.IsNullOrWhiteSpace(selected)?null:selected;
    }

    private static CampusException Error(CampusErrorKind kind, string message) => new(kind, message);
    private static async Task<T> Guard<T>(Func<Task<T>> action)
    {
        try { return await action(); }
        catch (DbUpdateConcurrencyException) { throw Error(CampusErrorKind.Conflict, "记录已被修改，请刷新后重试。"); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException s && s.SqliteErrorCode == 19)
        { throw Error(CampusErrorKind.Conflict, "数据约束冲突，请检查课程关联或输入内容。"); }
        catch (SqliteException e) when (e.SqliteErrorCode == 19)
        { throw Error(CampusErrorKind.Conflict, "数据约束冲突，请检查课程关联或输入内容。"); }
        catch (DbUpdateException e) when (e.InnerException is SqlException sql && sql.Number is 2627 or 2601 or 547)
        { throw Error(CampusErrorKind.Conflict, "SQL Server数据约束冲突，请检查课程关联或输入。"); }
        catch (SqlException e) when (e.Number is 2627 or 2601 or 547)
        { throw Error(CampusErrorKind.Conflict, "SQL Server数据约束冲突，请检查课程关联或输入。"); }
        // Persisted date/time values are text in SQLite. Corrupt or imported malformed
        // date strings must return the documented db_unavailable response, not HTTP 500.
        catch (Exception e) when (e is FormatException or OverflowException)
        { throw Error(CampusErrorKind.DbUnavailable, "本地数据库包含无效的日期或时间数据，请检查数据完整性。"); }
        catch (Exception e) when (e is DbUpdateException or SqliteException or SqlException or InvalidOperationException or IOException or UnauthorizedAccessException)
        { throw Error(CampusErrorKind.DbUnavailable, "本地数据库暂时不可用，请稍后重试。"); }
    }
    private async Task<string> ActiveStudentAsync(CancellationToken ct)
    {
        var sid = _studentId ?? await _db.AppSettings.AsNoTracking()
            .Where(x=>x.SettingKey=="active_demo_student_id").Select(x=>x.SettingValue).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(sid) || !await _db.Students.AnyAsync(x=>x.Id==sid,ct))
            throw Error(CampusErrorKind.DbUnavailable, "本地演示档案缺失，请检查初始化数据。");
        return sid;
    }

    public async Task<bool> IsReadyAsync(CancellationToken ct)
    {
        try
        {
            // An orphaned active-student setting must not mark the store healthy.
            if(_studentId is not null)return await _db.Database.CanConnectAsync(ct)&&await _db.Students.AnyAsync(s=>s.Id==_studentId,ct);
            return await _db.Database.CanConnectAsync(ct)
                && await (from setting in _db.AppSettings.AsNoTracking()
                          join student in _db.Students.AsNoTracking()
                            on setting.SettingValue equals student.Id
                          where setting.SettingKey=="active_demo_student_id"
                          select student.Id).AnyAsync(ct);
        }
        catch (Exception e) when (e is SqliteException or SqlException or DbUpdateException or InvalidOperationException)
        { return false; }
    }

    public Task<StudentProfileDto?> GetProfileAsync(CancellationToken ct) => Guard<StudentProfileDto?>(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        var s=await _db.Students.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==sid,ct);
        if (s is null) return null;
        var profile=(await CampusSupplementStore.ReadAsync(_db,"SELECT * FROM student_profiles WHERE student_id=@sid",sid,ct)).FirstOrDefault();
        string? Value(string key)=>profile is not null && profile.TryGetValue(key,out var value)?value:null;
        return new StudentProfileDto(s.Id,s.DisplayName,s.College,s.Major,s.GradeYear,true,s.StudentNumber,Value("account"),Value("gender"),Value("identity_status"),Value("identity_type"),Value("residence_status"),Value("dorm_building"),Value("dorm_room"),Value("position"));
    });

    public Task<IReadOnlyList<TermDto>> GetTermsAsync(CancellationToken ct) => Guard<IReadOnlyList<TermDto>>(async () =>
    {
        var test = _studentId == LocalTestAccount.StudentId;
        var terms=await _db.Terms.AsNoTracking().Where(x=>test?x.Id.StartsWith("test-term-"):!x.Id.StartsWith("test-term-")).OrderByDescending(x=>x.StartDate).ToListAsync(ct);
        return terms.Select(x=>new TermDto(x.Id,x.Name,DateOnly.ParseExact(x.StartDate,"yyyy-MM-dd",CultureInfo.InvariantCulture),x.WeekCount,x.IsCurrent)).ToList();
    });

    public Task<TermDto?> GetTermAsync(string id,CancellationToken ct) => Guard<TermDto?>(async () =>
    {
        var test = _studentId == LocalTestAccount.StudentId;
        var x=await _db.Terms.AsNoTracking().FirstOrDefaultAsync(t=>t.Id==id&&(test?t.Id.StartsWith("test-term-"):!t.Id.StartsWith("test-term-")),ct);
        return x is null ? null : new TermDto(x.Id,x.Name,DateOnly.ParseExact(x.StartDate,"yyyy-MM-dd",CultureInfo.InvariantCulture),x.WeekCount,x.IsCurrent);
    });

    private static CourseDto Map(Course c) => new(c.Id,c.Name,c.Teacher,c.Location,
        (DayOfWeek)(c.DayOfWeek % 7),c.StartSection,c.EndSection,
        c.Weeks.Select(w=>w.WeekNumber).OrderBy(x=>x).ToArray(),c.TermId);

    public Task<IReadOnlyList<CourseDto>> GetCoursesAsync(string termId,CancellationToken ct) => Guard<IReadOnlyList<CourseDto>>(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        var values=await _db.Courses.AsNoTracking().Include(c=>c.Weeks)
            .Where(c=>c.TermId==termId && c.Enrollments.Any(e=>e.StudentId==sid))
            .OrderBy(c=>c.DayOfWeek).ThenBy(c=>c.StartSection).ThenBy(c=>c.Name).ToListAsync(ct);
        return values.Select(Map).ToList();
    });

    public Task<IReadOnlyList<GradeDto>> GetGradesAsync(string termId,CancellationToken ct) => Guard<IReadOnlyList<GradeDto>>(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        var rows=await (from grade in _db.Grades.AsNoTracking()
            join course in _db.Courses.AsNoTracking() on grade.CourseId equals course.Id
            where grade.StudentId==sid && course.TermId==termId
            orderby course.Name
            select new {grade,course}).ToListAsync(ct);
        var details=(await CampusSupplementStore.ReadAsync(_db,"SELECT course_id,course_type FROM course_details",null,ct)).ToDictionary(r=>r["course_id"]!,r=>r["course_type"]);
        return rows.Select(x=>new GradeDto(x.course.Id,x.course.Name,(decimal)x.grade.Credits,
            x.grade.Score is null?null:(decimal?)x.grade.Score.Value,
            x.grade.GradePoint is null?null:(decimal?)x.grade.GradePoint.Value,x.course.TermId,details.GetValueOrDefault(x.course.Id))
            { CourseCode=x.course.CourseCode, Passed=sid!=LocalTestAccount.StudentId||x.grade.Score is null?null:x.grade.Score>=60,
              CourseProperty=sid!=LocalTestAccount.StudentId?null:details.GetValueOrDefault(x.course.Id)=="通识选修"?"选修":"必修",
              ScoreDetails=sid!=LocalTestAccount.StudentId?null:x.grade.Score is null?"测试场景：成绩尚未公布":"测试成绩：百分制；用于检查成绩显示、通过状态与统计" }).ToList();
    });

    public Task<IReadOnlyList<ExamDto>> GetExamsAsync(string termId,CancellationToken ct) => Guard<IReadOnlyList<ExamDto>>(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        var rows=await (from exam in _db.Exams.AsNoTracking()
            join course in _db.Courses.AsNoTracking() on exam.CourseId equals course.Id
            join enrollment in _db.Enrollments.AsNoTracking() on course.Id equals enrollment.CourseId
            where course.TermId==termId && enrollment.StudentId==sid
            select new {exam,course}).ToListAsync(ct);
        var seats=(await CampusSupplementStore.ReadAsync(_db,"SELECT exam_id,seat_number FROM exam_seats WHERE student_id=@sid",sid,ct)).ToDictionary(r=>r["exam_id"]!,r=>r["seat_number"]);
        return rows.Select(x=>new ExamDto(x.exam.Id,x.course.Name,
            x.exam.StartsAt is null?null:DateTimeOffset.Parse(x.exam.StartsAt,CultureInfo.InvariantCulture),
            x.exam.EndsAt is null?null:DateTimeOffset.Parse(x.exam.EndsAt,CultureInfo.InvariantCulture),
            x.exam.Location,x.course.TermId,seats.GetValueOrDefault(x.exam.Id)))
            .OrderBy(x=>x.StartsAt is null).ThenBy(x=>x.StartsAt).ThenBy(x=>x.CourseName).ToList();
    });

    public Task<IReadOnlyList<LinkDto>> GetLinksAsync(CancellationToken ct) => Guard<IReadOnlyList<LinkDto>>(async () =>
    {
        var rows=await _db.CampusLinks.AsNoTracking().OrderBy(x=>x.Category).ThenBy(x=>x.Title).ToListAsync(ct);
        return rows.Select(x=>new LinkDto(x.Id,x.Title,x.Url,x.Category)).ToList();
    });

    private async Task EnsureNoScheduleOverlapAsync(string sid,string? exceptId,CourseUpsertRequest r,CancellationToken ct)
    {
        var dbDay=r.DayOfWeek==DayOfWeek.Sunday?7:(int)r.DayOfWeek;
        var candidates=await _db.Courses.AsNoTracking().Include(x=>x.Weeks)
            .Where(x=>x.TermId==r.TermId && x.DayOfWeek==dbDay && x.Id!=exceptId &&
                x.StartSection<=r.EndSection && x.EndSection>=r.StartSection &&
                x.Enrollments.Any(e=>e.StudentId==sid)).ToListAsync(ct);
        var overlapping=candidates.FirstOrDefault(x=>x.Weeks.Any(w=>r.WeekNumbers.Contains(w.WeekNumber)));
        if (overlapping is not null)
            throw Error(CampusErrorKind.Conflict,
                $"与《{overlapping.Name}》存在星期、节次及上课周次冲突，请调整课程时间或周次。");
    }

    public Task<CourseDto> CreateCourseAsync(CourseUpsertRequest r,CancellationToken ct) => Guard(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        // Acquire the SQLite write transaction BEFORE reading other courses. Concurrent
        // requests must not both pass an obsolete schedule-conflict check.
        await using var trx=await _db.Database.BeginTransactionAsync(ct);
        await EnsureNoScheduleOverlapAsync(sid,null,r,ct);
        var course=new Course {
            Id="local-"+Guid.NewGuid().ToString("N"),TermId=r.TermId,Name=r.Name.Trim(),
            Teacher=r.Teacher.Trim(),Location=r.Location.Trim(),
            DayOfWeek=r.DayOfWeek==DayOfWeek.Sunday?7:(int)r.DayOfWeek,
            StartSection=r.StartSection,EndSection=r.EndSection,
            Weeks=r.WeekNumbers.OrderBy(x=>x).Select(x=>new CourseWeek {WeekNumber=x}).ToList(),
            Enrollments=new List<Enrollment> {new(){StudentId=sid}}
        };
        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);
        await trx.CommitAsync(ct);
        return Map(course);
    });

    private async Task<Course> RequireOwnCourseAsync(string sid,string id,CancellationToken ct)
    {
        // /local/courses is only permitted to mutate user-created local records.
        if (!id.StartsWith("local-",StringComparison.Ordinal))
            throw Error(CampusErrorKind.NotFound,"未找到可修改的本地课程。");
        var course=await _db.Courses.Include(x=>x.Weeks).Include(x=>x.Enrollments)
            .FirstOrDefaultAsync(x=>x.Id==id && x.Enrollments.Any(e=>e.StudentId==sid),ct);
        if (course is null) throw Error(CampusErrorKind.NotFound,"未找到本机演示资料中的该课程。");
        if (course.Enrollments.Count>1)
            throw Error(CampusErrorKind.Conflict,"此课程关联多个演示学生，请先建立个人课程，不允许修改共享课程。");
        return course;
    }

    public Task<CourseDto> UpdateCourseAsync(string id,CourseUpsertRequest r,CancellationToken ct) => Guard(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        // Keep course ownership, grade/exam protection, overlap check and week replacement
        // inside one transaction so another writer cannot invalidate our preconditions.
        await using var trx=await _db.Database.BeginTransactionAsync(ct);
        var c=await RequireOwnCourseAsync(sid,id,ct);
        if (c.TermId!=r.TermId && (await _db.Grades.AnyAsync(g=>g.CourseId==id,ct) ||
                                      await _db.Exams.AnyAsync(e=>e.CourseId==id,ct)))
            throw Error(CampusErrorKind.Conflict,"该课程已有成绩或考试，不能更换学期。");
        await EnsureNoScheduleOverlapAsync(sid,id,r,ct);
        c.TermId=r.TermId;c.Name=r.Name.Trim();c.Teacher=r.Teacher.Trim();c.Location=r.Location.Trim();
        c.DayOfWeek=r.DayOfWeek==DayOfWeek.Sunday?7:(int)r.DayOfWeek;
        c.StartSection=r.StartSection;c.EndSection=r.EndSection;
        // Replacing the aggregate as one unit avoids EF tracking collisions on
        // repeated edits with overlapping week keys in the same scope.
        var wanted=r.WeekNumbers.OrderBy(w=>w).ToArray();
        foreach(var trackedWeek in c.Weeks.ToArray())
            _db.Entry(trackedWeek).State=EntityState.Detached;
        c.Weeks.Clear();
        await _db.CourseWeeks.Where(w=>w.CourseId==id).ExecuteDeleteAsync(ct);
        foreach(var week in wanted)
            c.Weeks.Add(new CourseWeek {CourseId=id,WeekNumber=week});
        await _db.SaveChangesAsync(ct);
        await trx.CommitAsync(ct);
        return Map(c);
    });

    public async Task DeleteCourseAsync(string id,CancellationToken ct)
    {
        await Guard(async () =>
    {
        var sid=await ActiveStudentAsync(ct);
        var course=await RequireOwnCourseAsync(sid,id,ct);
        if (await _db.Grades.AnyAsync(x=>x.CourseId==id,ct) ||
            await _db.Exams.AnyAsync(x=>x.CourseId==id,ct))
            throw Error(CampusErrorKind.Conflict,"该课程仍有成绩或考试记录，请先处理关联记录。");
        await using var trx=await _db.Database.BeginTransactionAsync(ct);
        // Atomic predicate protects newly added grades/exams or enrollments
        // between the application's precheck and the actual DELETE statement.
        var affected=await _db.Courses.Where(c=>c.Id==id
            && c.Enrollments.Any(e=>e.StudentId==sid)
            && !c.Enrollments.Any(e=>e.StudentId!=sid)
            && !_db.Grades.Any(g=>g.CourseId==c.Id)
            && !_db.Exams.Any(e=>e.CourseId==c.Id))
            .ExecuteDeleteAsync(ct);
        if (affected!=1)
        {
            if (await _db.Courses.AsNoTracking().AnyAsync(c=>c.Id==id,ct))
                throw Error(CampusErrorKind.Conflict,"课程关联数据已变化，已取消删除，请刷新后重试。");
            throw Error(CampusErrorKind.NotFound,"课程已不存在，请刷新后重试。");
        }
        await trx.CommitAsync(ct);
        _db.ChangeTracker.Clear(); // ExecuteDelete bypasses the change tracker.
        return true;
        });
    }
}
