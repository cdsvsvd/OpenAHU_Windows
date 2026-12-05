using OpenAHU.Contracts.Dtos;
using OpenAHU.Desktop.Features.Common;
using OpenAHU.Desktop.Features.Services;

namespace OpenAHU.Desktop.Features.Grades;

public sealed class GradesViewModel(IFeatureApi api) : TermPageViewModel(api)
{
    private GradeDto[] _items = [];
    public GradeDto[] Items { get => _items; private set { Set(ref _items, value); Changed(nameof(AveragePoint)); Changed(nameof(EarnedCredits)); } }
    public string AveragePoint => Summary?.Gpa?.ToString("0.00") ?? (Items.Where(i => i.GradePoint.HasValue && i.Credits > 0).Sum(i => i.Credits) is var credits && credits > 0 ? (Items.Where(i => i.GradePoint.HasValue && i.Credits > 0).Sum(i => i.GradePoint!.Value * i.Credits) / credits).ToString("0.00") : "—");
    public decimal EarnedCredits => Summary?.TotalCredits ?? Items.Where(i => (i.Passed ?? i.Score >= 60)).Sum(i => i.Credits);
    private GradeSummaryDto? _summary,_career;
    public GradeSummaryDto? Summary{get=>_summary;private set{Set(ref _summary,value);Changed(nameof(AveragePoint));Changed(nameof(EarnedCredits));Changed(nameof(HasOfficialSummary));Changed(nameof(RankText));Changed(nameof(PlanCreditsText));Changed(nameof(StatisticsText));Changed(nameof(CreditsLabel));Changed(nameof(GpaLabel));}}
    public GradeSummaryDto? CareerSummary{get=>_career;private set{Set(ref _career,value);Changed(nameof(CareerGpa));Changed(nameof(CareerCredits));Changed(nameof(CareerRank));}}
    public string GpaLabel=>Summary is null?"平均绩点":SelectedTerm?.Id=="school-all"?"全程平均绩点":"学期平均绩点";
    public string CreditsLabel=>Summary is null?"已修学分":SelectedTerm?.Id=="school-all"?"全程总学分":"学期总学分";
    public bool HasOfficialSummary=>Summary is not null;
    public string CareerGpa=>CareerSummary?.Gpa?.ToString("0.00")??"—";
    public string CareerCredits=>CareerSummary?.TotalCredits?.ToString("0.##")??"—";
    public string CareerRank=>CareerSummary?.MajorRank is {} rank?$"{rank} / {CareerSummary.MajorHeadCount}":"—";
    public string RankText=>Summary?.MajorRank is {} rank?$"{rank} / {Summary.MajorHeadCount}":"—";
    public string PlanCreditsText=>Summary is {} s?$"{s.InPlanCredits:0.##} / {s.OutPlanCredits:0.##}":"—";
    public string StatisticsText=>Summary?.UpdatedAt is {Length:>0} date?(Api is IGradeSummarySource{IsDemoSummary:true}?"测试数据统计 · 更新于 ":"学校公布的统计 · 更新于 ")+date:"";
    protected override TermDto[] PrepareTerms(TermDto[] terms)=>Api is IGradeSummarySource&&terms.Length>0&&(terms.All(t=>t.Id.StartsWith("school-",StringComparison.Ordinal))||Api is IGradeSummarySource{IsDemoSummary:true})?[new TermDto("school-all","全部已公布学期",terms.Min(t=>t.StartDate),1,false),..terms]:terms;
    private readonly Dictionary<string,GradeDto[]> _initialRows=new();
    protected override async Task<TermDto?> ChooseDefaultTermAsync(TermDto[] terms,CancellationToken ct)
    {
        if(terms.FirstOrDefault()?.Id=="school-all"){_initialRows["school-all"]=await Api.GetGradesAsync("school-all",ct);return terms[0];}
        if(terms.Length==0||!(terms.All(t=>t.Id.StartsWith("school-",StringComparison.Ordinal))||Api is IGradeSummarySource{IsDemoSummary:true}))return await base.ChooseDefaultTermAsync(terms,ct);
        foreach(var term in terms.OrderByDescending(t=>t.StartDate)){
            var grades=await Api.GetGradesAsync(term.Id,ct);_initialRows[term.Id]=grades;
            if(grades.Length>0)return term;
        }
        return await base.ChooseDefaultTermAsync(terms,ct);
    }
    protected override void ClearRows(){Items=[];Summary=null;CareerSummary=null;}
    protected override async Task LoadTermAsync(TermDto term, CancellationToken ct)
    {
        var items = _initialRows.Remove(term.Id,out var initial)?initial:await Api.GetGradesAsync(term.Id, ct);
        _initialRows.Clear();
        ct.ThrowIfCancellationRequested();
        Items = items;
        if(Api is IGradeSummarySource source){Summary=await source.GetGradeSummaryAsync(term.Id,ct);CareerSummary=term.Id=="school-all"?Summary:await source.GetGradeSummaryAsync("school-all",ct);}
        if (items.Length == 0) Notice = "本学期暂无成绩。";
    }
}




