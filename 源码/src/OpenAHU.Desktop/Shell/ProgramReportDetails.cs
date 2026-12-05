using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
namespace OpenAHU.Desktop.Shell;
internal static class ProgramReportDetails
{
 internal static string Build(string text,string? tablesJson){
 string E(string s)=>WebUtility.HtmlEncode(s);var output=new StringBuilder();
 var lines=text.Split('\n').Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();var info=lines.FirstOrDefault(s=>s.Contains("年级")&&s.Contains("专业"))??"";
 output.Append("<div class='profile-grid'>");var titleIndex=Array.FindIndex(lines,s=>s.Contains("培养方案完成情况")&&s.Contains("详情"));if(titleIndex>=0&&titleIndex+1<lines.Length)output.Append("<div><label>姓名</label><strong>"+E(lines[titleIndex+1])+"</strong></div>");
 foreach(Match m in Regex.Matches(info,@"(?<key>年级|学历层次|学生类别|专业院系|专业|行政班)[：:]\s*(?<value>.*?)(?=\s+(?:年级|学历层次|学生类别|专业院系|专业|行政班)[：:]|$)"))output.Append("<div><label>"+E(m.Groups["key"].Value)+"</label><strong>"+E(m.Groups["value"].Value.Trim())+"</strong></div>");
 var ratio=lines.FirstOrDefault(s=>Regex.IsMatch(s,@"^\d+(?:\.\d+)?\s*/\s*\d+(?:\.\d+)?$"));if(ratio is not null)output.Append("<div><label>已完成 / 要求学分</label><strong>"+E(ratio)+"</strong></div>");output.Append("</div><h3>培养方案课程检查明细</h3>");
 var rows=new List<string[]>();try{if(JsonNode.Parse(tablesJson??"[]") is JsonArray tables)foreach(var table in tables.OfType<JsonArray>())foreach(var row in table.OfType<JsonArray>()){var cells=row.Select(c=>c?.ToString().Trim()??"").ToArray();if(cells.Length==10&&cells[1].Any(char.IsDigit)&&!cells[0].Contains("课程名称"))rows.Add(cells);}}catch(System.Text.Json.JsonException){}
 rows=rows.GroupBy(c=>string.Join("\u001f",c)).Select(g=>g.First()).ToList();
 if(rows.Count>0){output.Append("<div class='course-table'><table><colgroup><col style='width:30%'><col style='width:10%'><col style='width:7%'><col style='width:6%'><col style='width:5%'><col style='width:6%'><col style='width:5%'><col style='width:9%'><col style='width:9%'><col style='width:13%'></colgroup><thead><tr>");foreach(var h in new[]{"课程名称","课程代码","开课学期","是否必修","学分","成绩","绩点","系统检查","最终检查","备注"})output.Append("<th>"+h+"</th>");output.Append("</tr></thead><tbody>");foreach(var row in rows){output.Append("<tr>");for(int i=0;i<row.Length;i++){var cell=i==0?Regex.Replace(row[i],@"^\d+\.\s*",""):row[i];output.Append("<td>"+E(cell)+"</td>");}output.Append("</tr>");}output.Append("</tbody></table></div><p class='detail-note'>共 "+rows.Count+" 项课程检查记录 · 按学校返回的原值列示</p>");}
 else output.Append("<p class='detail-note'>本机尚未保存课程检查表格，请刷新培养资料后再导出。现有学分模块和基本信息已保留。</p>");
 return output.ToString();
 }
 internal const string Css=".profile-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:16px;margin:20px 0 28px}.profile-grid div{padding:12px;background:#f5f9fc;border-radius:9px}.profile-grid label{display:block;color:#7a909f;font-size:12px;margin-bottom:7px}.profile-grid strong{font-size:14px;font-weight:500}h3{font-size:17px;margin:22px 0 14px}.course-table{overflow-x:auto}table{width:100%;border-collapse:collapse;font-size:12px;line-height:1.7}th{background:#e8f2f8;color:#315d78;font-weight:600}th,td{border:1px solid #dfe9f0;padding:9px 7px;text-align:left;overflow-wrap:anywhere}td:first-child{min-width:130px}tbody tr:nth-child(even){background:#f8fbfd}.detail-note{color:#8096a5;font-size:12px}@media print{details{border:0;padding:0}summary{display:none}.profile-grid{grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;break-inside:avoid}.course-table{overflow:visible}table{font-size:9px;table-layout:fixed}th,td{padding:5px 3px}td:first-child{min-width:0;width:20%}thead{display:table-header-group}tr{break-inside:avoid}.profile-grid strong{font-size:11px}}";
}
