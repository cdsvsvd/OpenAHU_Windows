namespace OpenAHU.Contracts.Dtos;

/// <summary>
/// 成绩（students -> enrollments -> courses -> grades）。
/// 本版只转述数据库中的演示分数，不推导、不宣称任何官方绩点算法。
/// </summary>
/// <param name="CourseId">课程主键。</param>
/// <param name="CourseName">课程名称（便于前端直接展示，避免二次请求）。</param>
/// <param name="Credits">学分，数据库约束 0–50。</param>
/// <param name="Score">百分制分数；<c>null</c> 表示未公布——不得以 0 代替。</param>
/// <param name="GradePoint">绩点；<c>null</c> 表示未公布或项目未提供。</param>
/// <param name="TermId">课程所属学期主键（来自 courses.term_id）。</param>
public sealed record GradeDto(
    string CourseId,
    string CourseName,
    decimal Credits,
    decimal? Score,
    decimal? GradePoint,
    string TermId,
    string? CourseType = null)
{
    /// <summary>学校公布的原始成绩文本，保留等级成绩。</summary>
    public string? ScoreText { get; init; }
    /// <summary>学校公布的通过状态；未提供时为空。</summary>
    public bool? Passed { get; init; }
    /// <summary>学校课程代码。</summary>
    public string? CourseCode { get; init; }
    /// <summary>成绩所属学期名称。</summary>
    public string? TermName { get; init; }
    /// <summary>课程列表的辅助说明。</summary>
    public string CourseSubline=>string.Join(" · ",new[]{TermName,CourseCode}.Where(v=>!string.IsNullOrWhiteSpace(v)));
    /// <summary>必修、选修等课程性质。</summary>
    public string? CourseProperty { get; init; }
    /// <summary>学校返回的分项成绩明细，不推算缺失分项。</summary>
    public string? ScoreDetails { get; init; }
    /// <summary>课程展开区域的可读资料。</summary>
    public string DetailText => string.Join("    ·    ",new[]{string.IsNullOrWhiteSpace(CourseCode)?null:"课程代码："+CourseCode,string.IsNullOrWhiteSpace(CourseProperty)?null:"课程性质："+CourseProperty,Passed is null?null:Passed.Value?"修读结果：已通过":"修读结果：未通过",ScoreDetails}.Where(v=>!string.IsNullOrWhiteSpace(v)));
    /// <summary>供界面显示的成绩，不把等级换算成虚构分数。</summary>
    public string ScoreDisplay => !string.IsNullOrWhiteSpace(ScoreText) ? ScoreText : Score?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "未公布";
}




