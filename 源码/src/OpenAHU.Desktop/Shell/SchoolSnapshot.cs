using System.IO;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenAHU.Contracts.Dtos;

namespace OpenAHU.Desktop.Shell;

public sealed record SchoolSnapshot(StudentProfileDto Profile, TermDto[] Terms, CourseDto[] Courses,
    GradeDto[] Grades, ExamDto[] Exams, string CurrentTerm, DateTimeOffset UpdatedAt,
    Dictionary<string,string> AdditionalPages)
{
    public string[] PendingSections { get; init; }=[];
    public GradeSummaryDto[] GradeSummaries { get; init; }=[];
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","SchoolData");
    public static string FilePath => Path.Combine(Folder,"school-data.json");
    private static string S(JsonNode? n) => n?.ToString()??"";
    private static decimal? Number(JsonNode? n) => decimal.TryParse(S(n),NumberStyles.Number,CultureInfo.InvariantCulture,out var v)?v:null;
    private static IEnumerable<JsonNode> Nodes(JsonNode? n) => n is JsonArray a?a.OfType<JsonNode>():[];
    private static string TermId(JsonNode? n)=>"school-"+S(n);
    public static string? ConfirmedStudentKey(IReadOnlyList<JsonObject> records,string account){
        foreach(var record in records.Reverse()){
            var match=Regex.Match(S(record["path"]),@"/student-info/info/(\d+)$");if(!match.Success)continue;
            var cells=Nodes(record["data"]?["tables"]).SelectMany(Nodes).SelectMany(Nodes).Select(S).Select(v=>v.Trim()).ToArray();
            for(var i=0;i+1<cells.Length;i++)if(cells[i]=="学号"&&cells[i+1].Equals(account,StringComparison.OrdinalIgnoreCase))return match.Groups[1].Value;
        }
        return null;
    }
    public static SchoolSnapshot Parse(IReadOnlyList<JsonObject> records,bool allowMissingGrades=false)
    {
        JsonNode Data(string suffix)=>records.LastOrDefault(r=>S(r["kind"])=="response"&&S(r["path"]).EndsWith(suffix,StringComparison.OrdinalIgnoreCase))?["data"]??throw new InvalidDataException("尚未读到"+suffix);
        var profilePage=records.LastOrDefault(r=>S(r["kind"])=="page"&&S(r["path"]).Contains("/student-info/info/"))?["data"]??throw new InvalidDataException("尚未读到学籍资料");
        var cells=Nodes(profilePage["tables"]).SelectMany(Nodes).SelectMany(Nodes).Select(S).ToArray();
        string Field(string key){for(var i=0;i<cells.Length-1;i++)if(cells[i].Trim()==key)return cells[i+1].Trim();return "";}
        var text=S(profilePage["text"]);
        var account=Field("学号");
        var name=Regex.Match(text,@"(?:主修|辅修)\s*\n([^\n]+)").Groups[1].Value.Trim();
        if(string.IsNullOrEmpty(name)||string.IsNullOrEmpty(account))throw new InvalidDataException("学籍姓名或账号缺失");
        var profile=new StudentProfileDto("school-"+account,name,Field("专业院系"),Field("专业"),int.TryParse(Field("年级"),out var year)?year:null,false,account,account,
            (Field("性别") is "男" or "女"?Field("性别"):Regex.Match(text,@"\n(男|女)\s").Groups[1].Value),Field("学籍状态"),Field("学历层次"),null,null,null,null);
        var courseData=Data("/course-table/get-data");
        var lessons=Nodes(courseData["lessons"]).ToArray();
        var semester=lessons.FirstOrDefault()?["semester"]??records.LastOrDefault(r=>S(r["path"]).Contains("/ws/semester/get/"))?["data"]??throw new InvalidDataException("学期资料缺失");
        var current=TermId(semester["id"]);
        var gradeDatas=records.Select(r=>r["data"]).OfType<JsonObject>().Where(o=>o["semesterId2studentGrades"] is JsonObject).ToArray();
        if(gradeDatas.Length==0&&!allowMissingGrades)throw new InvalidDataException("成绩资料尚未读完");
        var termNodes=gradeDatas.SelectMany(g=>Nodes(g["semesters"])).Append(semester).GroupBy(n=>S(n["id"])).Select(g=>g.Last());
        var terms=termNodes.Select(n=>{
            var start=DateOnly.ParseExact(S(n["startDate"]),"yyyy-MM-dd",CultureInfo.InvariantCulture);
            var end=DateOnly.ParseExact(S(n["endDate"]),"yyyy-MM-dd",CultureInfo.InvariantCulture);
            return new TermDto(TermId(n["id"]),S(n["nameZh"]),start,Math.Clamp((end.DayNumber-start.DayNumber+7)/7,1,30),TermId(n["id"])==current);
        }).OrderByDescending(t=>t.StartDate).ToArray();
        var courses=new List<CourseDto>();
        var printData=records.LastOrDefault(r=>S(r["kind"])=="response"&&Regex.IsMatch(S(r["path"]),@"/course-table/semester/\d+/print-data$"))?["data"];
        var studentTable=Nodes(printData?["studentTableVms"]).FirstOrDefault(t=>S(t["code"])==account)??throw new InvalidDataException("学校具体排课数据尚未返回，保留上次课表");
        var lessonMap=lessons.ToDictionary(l=>S(l["id"]));
        foreach(var activity in Nodes(studentTable["activities"])){
            var id=S(activity["lessonId"]);lessonMap.TryGetValue(id,out var lesson);
            var weeks=Nodes(activity["weekIndexes"]).Select(n=>n.GetValue<int>()).Distinct().Order().ToArray();
            var day=activity["weekday"]?.GetValue<int>()??0;
            var start=activity["startUnit"]?.GetValue<int>()??0;var end=activity["endUnit"]?.GetValue<int>()??0;
            if(day<1||day>7||start<1||end>13||end<start||weeks.Length==0||weeks.Any(w=>w<1||w>terms.Single(t=>t.Id==current).WeekCount))throw new InvalidDataException("学校排课的周次或节次不完整");
            var courseName=SpecificName(S(activity["courseName"]),S(lesson?["minorCourse"]?["nameZh"]));
            var teacherNames=Nodes(activity["teacherNames"]).Select(S).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct();
            var location=NormalizeLocation(S(activity["campus"])+" "+S(activity["room"]));
            courses.Add(ApplyConfirmedCourseName(new CourseDto($"school-{id}-{courses.Count}",courseName,string.Join("、",teacherNames),location,(DayOfWeek)(day%7),start,end,weeks,current)));
        }
        var grades=new List<GradeDto>();
        foreach(var gradeData in gradeDatas)if(gradeData["semesterId2studentGrades"] is JsonObject groups)foreach(var group in groups)foreach(var grade in Nodes(group.Value)){
            var score=S(grade["gaGrade"]);var credits=Number(grade["minorCourseCredits"])??Number(grade["credits"])??0;
            grades.Add(new GradeDto("school-grade-"+S(grade["id"]),SpecificName(S(grade["courseName"]),S(grade["minorCourseName"])),credits,Number(grade["gaGrade"]),Number(grade["gp"]),"school-"+group.Key,S(grade["courseTaxon"])){ScoreText=score,Passed=grade["passed"]?.GetValue<bool>(),CourseCode=S(grade["courseCode"]),TermName=S(grade["semesterName"]),CourseProperty=S(grade["courseProperty"]),ScoreDetails=GradeDetailText(grade["gradeDetail"])});
        }
        var examPage=records.LastOrDefault(r=>S(r["kind"])=="page"&&S(r["path"]).Contains("/exam-arrange/info/"))?["data"]??throw new InvalidDataException("考试页面尚未读完");
        var exams=new List<ExamDto>();
        foreach(Match m in Regex.Matches(S(examPage["text"]),@"(?<date>\d{4}-\d{2}-\d{2})\s+(?<start>\d{2}:\d{2})[~～—\-](?<end>\d{2}:\d{2})\s*\n(?<location>[^\n]+?)\s*座位号[（(](?<seat>[^)）]+)[)）]\s*\n\s*(?<name>[^\n]+)")){
            var begins=DateTimeOffset.ParseExact(m.Groups["date"].Value+" "+m.Groups["start"].Value+" +08:00","yyyy-MM-dd HH:mm zzz",CultureInfo.InvariantCulture);
            var ends=DateTimeOffset.ParseExact(m.Groups["date"].Value+" "+m.Groups["end"].Value+" +08:00","yyyy-MM-dd HH:mm zzz",CultureInfo.InvariantCulture);
            exams.Add(new ExamDto("school-exam-"+exams.Count,m.Groups["name"].Value.Trim(),begins,ends,NormalizeLocation(m.Groups["location"].Value),current,m.Groups["seat"].Value));
        }
        if(exams.Count==0&&!Regex.IsMatch(S(examPage["text"]),"暂无|无考试|没有|未安排|未结束"))throw new InvalidDataException("考试页面格式待适配，未替换已保存资料");
        var extra=records.Where(r=>S(r["kind"])=="page"&&S(r["path"]).Contains("program-completion",StringComparison.OrdinalIgnoreCase)).GroupBy(r=>S(r["path"])).ToDictionary(g=>g.Key,g=>S(g.Last()["data"]?["text"]));
        foreach(var page in records.Where(r=>S(r["kind"])=="page"&&S(r["path"]).Contains("program-completion")))if(page["data"]?["tables"] is {} tables)extra[S(page["path"])+":tables"]=tables.ToJsonString();
        var statistic=records.Where(r=>S(r["kind"])=="page").Select(r=>r["data"]?["gradeStatistics"]).LastOrDefault(n=>n is JsonObject);
        var summaries=new List<GradeSummaryDto>();
        if(statistic is not null){
            var head=(int?)Number(statistic["majorHeadCount"]);var updated=S(statistic["updatedDateTimeStr"]);
            GradeSummaryDto Summary(JsonNode n,string term)=>new(term,Number(n["gpa"]),Number(n["totalCredits"]),Number(n["inPlanCredits"]),Number(n["outPlanCredits"]),(int?)Number(n["majorRank"]),head,updated);
            summaries.Add(Summary(statistic,"school-all"));foreach(var n in Nodes(statistic["gpaSemesterSubs"]))summaries.Add(Summary(n,TermId(n["semesterId"])));
        }
        return new SchoolSnapshot(profile,terms,courses.ToArray(),grades.GroupBy(g=>g.CourseId).Select(g=>g.Last()).ToArray(),exams.ToArray(),current,DateTimeOffset.Now,extra){GradeSummaries=summaries.ToArray(),PendingSections=allowMissingGrades?["grades"]:[]};
    }
    public static string GradeDetailText(JsonNode? node){
        var value=System.Net.WebUtility.HtmlDecode(Regex.Replace(S(node),"<[^>]+>"," "));
        value=Regex.Replace(value,@"\s+"," ").Trim();
        return value.Length>0?value:"学校未提供分项成绩";
    }
    public static CourseDto ApplyConfirmedCourseName(CourseDto course)
    {
        // 学校将本课的36学时理论与18学时实验归在同一课头；用户确认此活动为实验段。
        if(course.Id.StartsWith("school-213741-",StringComparison.Ordinal)&&course.Name=="软件工程"&&
            course.DayOfWeek==DayOfWeek.Tuesday&&course.StartSection==1&&course.EndSection==2&&
            course.Location.Contains("实验楼D楼301",StringComparison.Ordinal))
            return course with{Name="软件工程实验"};
        return course;
    }
    public static string SpecificName(string name,string minor){
        if(string.IsNullOrWhiteSpace(minor)||name.EndsWith(minor,StringComparison.Ordinal))return name;
        return minor.StartsWith(name,StringComparison.Ordinal)?minor:name+" · "+minor;
    }
    public static string NormalizeLocation(string text){
        var words=Regex.Split(text.Trim(),@"\s+").Where(s=>s.Length>0).ToList();
        for(var i=words.Count-2;i>=0;i--)if(words[i].Length>=3&&words[i+1].StartsWith(words[i],StringComparison.Ordinal))words.RemoveAt(i);
        return string.Join(" ",words);
    }
    public static int[] ParseWeeks(string value){
        var odd=value.Contains('单');var even=value.Contains('双');value=Regex.Replace(value,@"[（(].*?[)）]","");var result=new SortedSet<int>();
        foreach(var part in value.Split(',')){var m=Regex.Match(part.Trim(),@"^(\d+)(?:[~\-](\d+))?$");if(!m.Success)throw new InvalidDataException("无法解析周次");var a=int.Parse(m.Groups[1].Value);var b=m.Groups[2].Success?int.Parse(m.Groups[2].Value):a;if(a<1||b>30||b<a)throw new InvalidDataException("周次超出范围");for(var i=a;i<=b;i++)if((!odd||i%2==1)&&(!even||i%2==0))result.Add(i);}
        return result.ToArray();
    }
    private static string AccountPath(string account)=>Path.Combine(Folder,"account-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(account)))[..16]+".json");
    internal async Task SaveAccountOnlyAsync(){Directory.CreateDirectory(Folder);var path=AccountPath(Profile.Account!);await File.WriteAllTextAsync(path+".tmp",JsonSerializer.Serialize(this));File.Move(path+".tmp",path,true);}
    public async Task SaveAsync(){var previous=Load(Profile.Account!);var value=this;if(previous is not null){var replacedTerms=Grades.Select(g=>g.TermId).ToHashSet();value=this with{Grades=previous.Grades.Where(g=>!replacedTerms.Contains(g.TermId)).Concat(Grades).ToArray(),Terms=previous.Terms.Concat(Terms).GroupBy(t=>t.Id).Select(g=>g.Last()).OrderByDescending(t=>t.StartDate).ToArray(),GradeSummaries=previous.GradeSummaries.Concat(GradeSummaries).GroupBy(g=>g.TermId).Select(g=>g.Last()).ToArray()};}Directory.CreateDirectory(Folder);var temp=FilePath+".tmp";await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(value));File.Move(temp,FilePath,true);var accountPath=AccountPath(Profile.Account!);await File.WriteAllTextAsync(accountPath+".tmp",JsonSerializer.Serialize(value));File.Move(accountPath+".tmp",accountPath,true);}
    public static SchoolSnapshot? Load(string account){try{var s=JsonSerializer.Deserialize<SchoolSnapshot>(File.ReadAllText(File.Exists(AccountPath(account))?AccountPath(account):FilePath));return s?.Profile.Account==account?s with{Courses=s.Courses.Select(ApplyConfirmedCourseName).ToArray()}:null;}catch(IOException){return null;}catch(JsonException){return null;}}
}






