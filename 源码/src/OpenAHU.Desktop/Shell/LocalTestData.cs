using System.Globalization;
using System.IO;
using System.Text.Json;
using OpenAHU.Contracts.Dtos;
using OpenAHU.Contracts.Local;
using OpenAHU.Desktop.Features.Resources;
using OpenAHU.Desktop.Features.Services;

namespace OpenAHU.Desktop.Shell;

/// <summary>Builds test progress and sharing cache from live SQL API results.</summary>
internal static class LocalTestData
{
    public static async Task RefreshAsync(IFeatureApi api)
    {
        var ct = CancellationToken.None;
        var profile = await api.GetProfileAsync(ct);
        if (profile.Account != LocalTestAccount.Account || !profile.IsDemo)
            throw new InvalidOperationException("本地测试档案不匹配，已停止加载。");
        var terms = await api.GetTermsAsync(ct);
        var current = terms.Single(t => t.IsCurrent);
        var courses = new List<CourseDto>();
        var grades = new List<GradeDto>();
        var exams = new List<ExamDto>();
        foreach (var term in terms)
        {
            courses.AddRange(await api.GetCoursesAsync(term.Id, ct));
            grades.AddRange(await api.GetGradesAsync(term.Id, ct));
            exams.AddRange(await api.GetExamsAsync(term.Id, ct));
        }
        string N(decimal number) => number.ToString("0.##", CultureInfo.InvariantCulture);
        var passed = grades.Where(g => g.Score >= 60).Sum(g => g.Credits);
        var text = $"培养方案完成情况 - 详情\n测试同学\n学号：{LocalTestAccount.Account}\n年级：2024 学历层次：普通本科 学生类别：普通学生 专业院系：互联网学院（测试） 专业：网络空间安全（测试） 行政班：2024级测试1班\n{N(passed)} / 165\n已完成/要求学分\n";
        foreach (var (name, required, predicate) in new (string, decimal, Func<GradeDto, bool>)[] {
            ("通识必修", 45m, g => g.CourseType == "通识必修"),
            ("专业必修", 70m, g => g.CourseType == "专业必修"),
            ("实践教育", 30m, g => g.CourseType == "实践教育"),
            ("自主发展", 20m, g => g.CourseType == "通识选修") })
        {
            var earned = grades.Where(g => g.Score >= 60 && predicate(g)).Sum(g => g.Credits);
            text += $"{name}\n学分：要求{N(required)}，已完成{N(earned)}\n{(earned >= required ? "通过" : "未通过")}\n";
        }
        text += "全部资料为虚构测试数据，培养要求用于演示。";
        var rows = new List<string[]> { new[] { "课程名称", "课程代码", "开课学期", "是否必修", "学分", "成绩", "绩点", "系统检查情况", "最终检查情况", "备注" } };
        foreach (var g in grades)
            rows.Add([g.CourseName, g.CourseCode ?? g.CourseId, terms.Single(t => t.Id == g.TermId).Name,
                g.CourseType == "通识选修" ? "选修" : "必修", N(g.Credits), g.Score is {} score ? N(score) : "未公布", g.GradePoint is {} gp ? N(gp) : "—",
                g.Score is null ? "待公布" : g.Score >= 60 ? "通过" : "未通过", g.Score is null ? "待公布" : g.Score >= 60 ? "通过" : "未通过", "虚构测试数据"]);
        var pages = new Dictionary<string, string> {
            ["test/program-completion"] = text,
            ["test/program-completion:tables"] = JsonSerializer.Serialize(new[] { rows }) };
        var snapshot = new SchoolSnapshot(profile, terms, courses.ToArray(), grades.ToArray(), exams.ToArray(), current.Id, DateTimeOffset.Now, pages);
        await snapshot.SaveAccountOnlyAsync();
        var store = new ResourceStore(LocalTestAccount.Account);
        var marker = Path.Combine(SchoolSnapshot.Folder, "test-resource-fixture-v1");
        if (!File.Exists(marker))
        {
            foreach (var name in new[] { "课程资料", "实验报告", "复习计划" })
            {
                var folder = store.Validate(Path.Combine(store.Root, name));
                Directory.CreateDirectory(folder);
                var file = store.Validate(Path.Combine(folder, "测试说明.txt"));
                if (!File.Exists(file)) await File.WriteAllTextAsync(file, $"安大通本地测试资料：{name}。\r\n可测试文件夹进入、重命名、文件上传和默认应用打开。\r\n本文件仅属于{LocalTestAccount.Account}测试账号。");
            }
            await File.WriteAllTextAsync(marker, "v1");
        }
    }
}
