using OpenAHU.Contracts.Dtos;
using OpenAHU.Contracts.Local;
using OpenAHU.Desktop.Features.Services;

namespace OpenAHU.Desktop.Shell;

// Only aggregates SQL-backed test records; CRUD still goes through the local API.
internal sealed class LocalTestApi(IFeatureApi local) : IFeatureApi, IGradeSummarySource, IDisposable
{
    public bool IsDemoSummary => true;
    public Task<StudentProfileDto> GetProfileAsync(CancellationToken ct) => local.GetProfileAsync(ct);
    public Task<DataStatusDto> GetDataStatusAsync(CancellationToken ct) => local.GetDataStatusAsync(ct);
    public Task<HealthDto> GetHealthAsync(CancellationToken ct) => local.GetHealthAsync(ct);
    public Task<TermDto[]> GetTermsAsync(CancellationToken ct) => local.GetTermsAsync(ct);
    public Task<CourseDto[]> GetCoursesAsync(string id, CancellationToken ct) => local.GetCoursesAsync(id, ct);
    public async Task<GradeDto[]> GetGradesAsync(string id, CancellationToken ct)
    {
        var terms = await local.GetTermsAsync(ct);
        var rows = await Task.WhenAll(terms.Where(t => id == "school-all" || t.Id == id).Select(t => local.GetGradesAsync(t.Id, ct)));
        return rows.SelectMany(r => r).Select(g => g with { TermName = terms.First(t => t.Id == g.TermId).Name }).ToArray();
    }
    public async Task<GradeSummaryDto?> GetGradeSummaryAsync(string id, CancellationToken ct)
    {
        var rows = await GetGradesAsync(id, ct);
        var published = rows.Where(g => g.GradePoint.HasValue).ToArray();
        var weight = published.Sum(g => g.Credits);
        var credits = rows.Where(g => g.Score >= 60).Sum(g => g.Credits);
        return new(id, weight > 0 ? published.Sum(g => g.Credits * g.GradePoint!.Value) / weight : null,
            credits, credits, 0, 12, 120, "2026-12-05（虚构测试统计）");
    }
    public Task<ExamDto[]> GetExamsAsync(string id, CancellationToken ct) => local.GetExamsAsync(id, ct);
    public Task<LinkDto[]> GetLinksAsync(CancellationToken ct) => local.GetLinksAsync(ct);
    public Task<CourseDto> CreateCourseAsync(CourseUpsertRequest r, CancellationToken ct) => local.CreateCourseAsync(r, ct);
    public Task<CourseDto> UpdateCourseAsync(string id, CourseUpsertRequest r, CancellationToken ct) => local.UpdateCourseAsync(id, r, ct);
    public void Dispose() => (local as IDisposable)?.Dispose();
}
