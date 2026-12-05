using Microsoft.EntityFrameworkCore;
using OpenAHU.Contracts.Local;

namespace OpenAHU.Infrastructure;

/// <summary>Additive, versioned fictional fixtures. Never resets existing users or edited courses.</summary>
public static class TestAccountInitializer
{
    public static async Task InitializeAsync(CampusDbContext db, CancellationToken ct)
    {
        if (await db.AppSettings.AnyAsync(x => x.SettingKey == "test_account_seed_v1", ct)) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        const string sid = LocalTestAccount.StudentId;
        if (await db.Students.AnyAsync(x => x.Id == sid || x.StudentNumber == LocalTestAccount.Account, ct))
            throw new InvalidOperationException("测试账号已有资料，请核对test_account_seed_v1标记后继续，现有资料未被覆盖。");
        db.Students.Add(new Student { Id = sid, StudentNumber = LocalTestAccount.Account,
            DisplayName = "测试同学", College = "互联网学院（测试）", Major = "网络空间安全（测试）",
            GradeYear = 2024, CreatedAtUtc = "2026-09-15T00:00:00Z" });
        string[] starts = ["2024-09-02", "2025-02-24", "2025-09-01", "2026-03-02", "2026-09-07"];
        string[] names = ["2024-2025-1", "2024-2025-2", "2025-2026-1", "2025-2026-2", "2026-2027-1"];
        string[][] subjects = [
            ["高等数学A（一）", "大学英语（一）", "计算机导论", "程序设计基础", "思想道德与法治", "大学体育（一）", "军事理论", "程序设计实验"],
            ["高等数学A（二）", "大学英语（二）", "线性代数", "离散数学", "中国近现代史纲要", "大学体育（二）", "面向对象程序设计", "面向对象程序设计实验"],
            ["概率论与数理统计", "数据结构", "计算机组成原理", "电路与电子技术", "马克思主义基本原理", "大学体育（三）", "数据结构实验", "电路与电子技术实验"],
            ["计算机网络", "操作系统", "数据库原理", "信息安全数学基础", "形势与政策（四）", "大学体育（四）", "计算机网络实验", "操作系统实验"],
            ["软件工程实践", "数据库原理实验", "现代密码学", "网络安全技术", "形势与政策（五）", "职业规划与创新创业（五）", "操作系统实验", "微机原理与接口技术实验", "专业综合训练", "自主学习研讨（测试）"]
        ];
        var courses = new List<Course>();
        for (var t = 0; t < names.Length; t++)
        {
            var termId = "test-term-" + names[t];
            db.Terms.Add(new Term { Id = termId, Name = names[t] + "（测试）", StartDate = starts[t], WeekCount = 20, IsCurrent = t == 4 });
            for (var i = 0; i < subjects[t].Length; i++)
            {
                var course = new Course { Id = $"test-course-{t}-{i}", TermId = termId,
                    CourseCode = $"TEST{t + 1:00}{i + 1:00}", Name = subjects[t][i], Teacher = $"测试教师{i + 1}",
                    Location = $"龙河校区 测试教学楼{101 + i}", DayOfWeek = i % 7 + 1,
                    StartSection = i < 7 ? (i == 2 ? 11 : i == 3 ? 6 : 1) : 8,
                    EndSection = i < 7 ? (i == 2 ? 13 : i == 3 ? 7 : 3) : 10,
                    Weeks = Enumerable.Range(1, 18).Where(w => i != 4 && i != 5 || w % 2 == (i == 4 ? 1 : 0))
                        .Select(w => new CourseWeek { WeekNumber = w }).ToList() };
                courses.Add(course); db.Courses.Add(course);
            }
        }
        await db.SaveChangesAsync(ct);
        foreach (var c in courses) db.Enrollments.Add(new Enrollment { StudentId = sid, CourseId = c.Id });
        await db.SaveChangesAsync(ct);
        foreach (var c in courses)
        {
            var index = courses.IndexOf(c);
            double? score = c.Id == "test-course-4-9" ? null : index == 3 ? 58 : index == 4 ? 60 : index == 5 ? 100 : 75 + index % 23;
            var credits = c.Name.Contains("实验") || c.Name.Contains("政策") ? 1d : 3d;
            db.Grades.Add(new Grade { StudentId = sid, CourseId = c.Id, Credits = credits, Score = score,
                GradePoint = score is null ? null : score < 60 ? 0 : Math.Min(5, (score.Value - 50) / 10) });
        }
        for (var i = 0; i < 6; i++) db.Exams.Add(new Exam { Id = $"test-exam-{i}", CourseId = $"test-course-4-{i}",
            StartsAt = i == 5 ? null : $"2026-12-{21 + i:00}T{(i % 2 == 0 ? "09" : "14")}:00:00+08:00",
            EndsAt = i == 5 ? null : $"2026-12-{21 + i:00}T{(i % 2 == 0 ? "11" : "16")}:00:00+08:00",
            Location = i == 5 ? null : $"龙河校区 测试考场{201 + i}" });
        db.AppSettings.Add(new AppSetting { SettingKey = "test_account_seed_v1", SettingValue = "fictional-2026-12-05" });
        db.AppSettings.Add(new AppSetting { SettingKey = "test_data_updated_at_utc", SettingValue = "2026-12-05T00:00:00Z" });
        await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO student_profiles(student_id,account,gender,identity_status,identity_type,residence_status,dorm_building,dorm_room,position,data_origin) VALUES({sid},{LocalTestAccount.Account},{"男"},{"在籍"},{"普通本科"},{"住校"},{"测试宿舍楼1栋"},{"101"},{"学生"},{"虚构测试数据"})", ct);
        foreach (var c in courses)
        {
            var type = c.Name.Contains("实验") || c.Name.Contains("综合训练") ? "实践教育" : c.Name.Contains("自主学习") ? "通识选修" : c.Name.Contains("体育") || c.Name.Contains("英语") || c.Name.Contains("数学") ? "通识必修" : "专业必修";
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO course_details(course_id,course_type,data_origin) VALUES({c.Id},{type},{"虚构测试数据"})", ct);
        }
        for (var i = 0; i < 5; i++)
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO exam_seats(exam_id,student_id,seat_number,data_origin) VALUES({"test-exam-" + i},{sid},{(12 + i).ToString()},{"虚构测试数据"})", ct);
        await tx.CommitAsync(ct);
    }
}
