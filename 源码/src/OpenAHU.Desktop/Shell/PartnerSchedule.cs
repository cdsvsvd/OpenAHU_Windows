using System.Text.Json.Nodes;
using System.Globalization;
using OpenAHU.Contracts.Dtos;
namespace OpenAHU.Desktop.Shell;
public sealed record PartnerSchedule(CourseDto[] Courses,DateOnly StartDate,string TermName)
{
 public static PartnerSchedule Parse(IReadOnlyList<JsonObject> records,string account){
  string S(JsonNode? n)=>n?.ToString()??"";
  IEnumerable<JsonNode> Nodes(JsonNode? n)=>n is JsonArray a?a.OfType<JsonNode>():[];
  var data=records.LastOrDefault(r=>S(r["path"]).EndsWith("/course-table/get-data"))?["data"]??throw new System.IO.InvalidDataException("尚未收到课程列表");
  var lessons=Nodes(data["lessons"]).ToArray();
  var semester=lessons.FirstOrDefault()?["semester"]??records.LastOrDefault(r=>S(r["path"]).Contains("/ws/semester/get/"))?["data"]??throw new System.IO.InvalidDataException("尚未收到学期");
  var print=records.LastOrDefault(r=>System.Text.RegularExpressions.Regex.IsMatch(S(r["path"]),@"/course-table/semester/\d+/print-data$"))?["data"];
  var table=Nodes(print?["studentTableVms"]).SingleOrDefault(t=>S(t["code"])==account)??throw new System.IO.InvalidDataException("对方课表账号不匹配或尚未返回");
  var courses=Nodes(table["activities"]).Select((a,i)=>{var lesson=lessons.FirstOrDefault(l=>S(l["id"])==S(a["lessonId"]));var name=SchoolSnapshot.SpecificName(S(a["courseName"]),S(lesson?["minorCourse"]?["nameZh"]));return new CourseDto("partner-"+S(a["lessonId"])+"-"+i,name,string.Join("、",Nodes(a["teacherNames"]).Select(S)),SchoolSnapshot.NormalizeLocation(S(a["campus"])+" "+S(a["room"])),(DayOfWeek)((a["weekday"]?.GetValue<int>()??0)%7),a["startUnit"]?.GetValue<int>()??0,a["endUnit"]?.GetValue<int>()??0,Nodes(a["weekIndexes"]).Select(n=>n.GetValue<int>()).ToArray(),"partner-"+S(semester["id"]));}).ToArray();
  if(courses.Any(c=>c.StartSection<1||c.EndSection>13||c.StartSection>c.EndSection||c.WeekNumbers.Any(w=>w<1||w>30)))throw new System.IO.InvalidDataException("对方课表节次或周次无效");
  return new(courses,DateOnly.ParseExact(S(semester["startDate"]),"yyyy-MM-dd",CultureInfo.InvariantCulture),S(semester["nameZh"]));
 }
}
