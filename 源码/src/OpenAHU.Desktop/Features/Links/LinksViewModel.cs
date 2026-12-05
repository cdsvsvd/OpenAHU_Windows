using OpenAHU.Contracts.Dtos;
using OpenAHU.Desktop.Features.Common;
using OpenAHU.Desktop.Features.Services;
namespace OpenAHU.Desktop.Features.Links;
public sealed class LinksViewModel(IFeatureApi api) : PageViewModel(api)
{
    public LinkDto[] Items { get; } = [
        new("internet-exams", "互联网题库", "https://github.com/Zeraora-807/AHU-Internet-Exams-Archive", "互联网学院历年试题、实验与复习资料"),
        new("luckin", "瑞幸咖啡", "https://lkcoffee.com/", "瑞幸咖啡官方网站"),
        new("taobao", "淘宝官网", "https://www.taobao.com/", "淘宝官方网站"),
        new("ahu-food-guide", "安大美食图鉴", "openahu://food-guide", "安徽大学校园美食资料，可下载 Excel 表格")];
    public void DownloadResult(string text,bool success){if(success){Notice=text;Error="";}else{Error=text;Notice="";}}
    public override Task RefreshAsync() => Task.CompletedTask;
}
