namespace OpenAHU.Contracts.Dtos;

/// <summary>学校成绩页公布的统计，不由客户端重算。</summary>
public sealed record GradeSummaryDto(string TermId,decimal? Gpa,decimal? TotalCredits,decimal? InPlanCredits,
    decimal? OutPlanCredits,int? MajorRank,int? MajorHeadCount,string? UpdatedAt);
