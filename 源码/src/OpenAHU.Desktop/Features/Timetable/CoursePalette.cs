namespace OpenAHU.Desktop.Features.Timetable;

public sealed record CourseColorChoice(string Key,string Name,string Fill,string Accent);

public static class CoursePalette
{
    public static IReadOnlyList<CourseColorChoice> Choices {get;}=[
        new("blue","晴蓝","#DDEEFF","#499FE9"),new("green","竹绿","#E1F5E8","#60BE79"),
        new("orange","暖杏","#FFF0E4","#F4A166"),new("purple","雾紫","#EEE7FC","#9980D9"),
        new("teal","湖青","#DDF4F4","#25B9B6"),new("rose","浅玫","#FBE6EF","#D67D9D"),
        new("indigo","靛蓝","#E6ECFA","#758AC7"),new("gray","云灰","#EDF2F6","#8BA0B1")];
    public static CourseColorChoice Resolve(string? key,DayOfWeek day)=>Choices.FirstOrDefault(c=>c.Key==key)??Choices[(((int)day+6)%7)%5];
}
