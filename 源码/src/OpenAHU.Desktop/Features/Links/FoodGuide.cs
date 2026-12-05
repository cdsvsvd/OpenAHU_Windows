using System.IO;
namespace OpenAHU.Desktop.Features.Links;
public static class FoodGuide
{
 public static async Task ExportAsync(string destination){var temp=destination+".tmp-"+Guid.NewGuid().ToString("N");try{await using(var source=typeof(FoodGuide).Assembly.GetManifestResourceStream("OpenAHU.FoodGuide.xlsx")??throw new IOException("随附表格缺失。")){await using var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);await source.CopyToAsync(output);}File.Move(temp,destination,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
