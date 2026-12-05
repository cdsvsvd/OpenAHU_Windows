using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace OpenAHU.Desktop.Features.Common;
public sealed class WeatherCard:Border
{
 private readonly TextBlock _text=new(){Text="合肥 · 天气加载中",FontSize=14,Foreground=new SolidColorBrush(Color.FromRgb(55,99,127))};
 private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromMinutes(15)};
 private static readonly HttpClient Client=new(){Timeout=TimeSpan.FromSeconds(12)};
 private bool _busy;
 public WeatherCard(){Padding=new Thickness(18,10,18,10);CornerRadius=new CornerRadius(13);Background=Brushes.White;Child=_text;ToolTip="天气数据：Open-Meteo · 每15分钟更新";Loaded+=async(_,_)=>{_timer.Start();await RefreshAsync();};Unloaded+=(_,_)=>_timer.Stop();_timer.Tick+=async(_,_)=>await RefreshAsync();}
 private async Task RefreshAsync(){if(_busy)return;_busy=true;try{using var data=JsonDocument.Parse(await Client.GetStringAsync("https://api.open-meteo.com/v1/forecast?latitude=31.82&longitude=117.23&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m&timezone=Asia%2FShanghai"));var c=data.RootElement.GetProperty("current");var code=c.GetProperty("weather_code").GetInt32();var (icon,label)=code switch{0=>("☀","晴"),1 or 2=>("⛅","多云"),3=>("☁","阴"),45 or 48=>("☁","雾"),>=71 and <=77=>("❄","雪"),>=95=>("ϟ","雷雨"),_=>("☂","雨")};_text.Text=$"{icon}  合肥  {c.GetProperty("temperature_2m").GetDouble():0.#}°C  {label}\n体感 {c.GetProperty("apparent_temperature").GetDouble():0.#}°  ·  湿度 {c.GetProperty("relative_humidity_2m").GetInt32()}%\n风速 {c.GetProperty("wind_speed_10m").GetDouble():0.#} km/h  ·  {DateTime.Now:HH:mm} 更新";}catch{_text.Text="合肥 · 天气暂不可用\n请检查网络，稍后自动重试";}finally{_busy=false;}}
}
