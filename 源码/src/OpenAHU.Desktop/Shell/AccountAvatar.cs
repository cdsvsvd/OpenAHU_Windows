using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace OpenAHU.Desktop.Shell;
public sealed class AccountAvatar : OpenAHU.Desktop.Features.Common.ObservableObject
{
    public static AccountAvatar Current { get; } = new();
    private string _filePath;
    private ImageSource _image;
    private string? _gender;
    private bool _custom;
    public ImageSource Image { get => _image; private set { if (Set(ref _image, value) && System.Windows.Application.Current is not null) System.Windows.Application.Current.Resources["AccountAvatarImage"] = value; } }
    private AccountAvatar() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAHU", "Profile", "avatar.png")) { }
    internal AccountAvatar(string filePath)
    {
        _filePath = filePath;
        _image = DefaultImage();
        try { if (File.Exists(_filePath)) { _image = Read(_filePath); _custom=true; } } catch { }
        if (System.Windows.Application.Current is not null) System.Windows.Application.Current.Resources["AccountAvatarImage"] = _image;
    }
    public void UseAccount(string account,string? gender=null){
        _gender=gender;_custom=false;
        var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(account)))[..16];
        _filePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","Profile","avatar-"+key+".png");
        Image=DefaultImage(IsFemale);try{if(File.Exists(_filePath)){Image=Read(_filePath);_custom=true;}}catch{}
    }
    private bool IsFemale=>_gender?.Trim()=="女"||string.Equals(_gender?.Trim(),"female",StringComparison.OrdinalIgnoreCase);
    public void SetGender(string? gender){_gender=gender;if(!_custom)Image=DefaultImage(IsFemale);}
    private static ImageSource DefaultImage(bool female=false)
    {
        if(female)return FemaleImage();
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new LinearGradientBrush(Color.FromRgb(222,238,255), Color.FromRgb(190,218,247), 90), null, new EllipseGeometry(new System.Windows.Point(32,32),32,32)));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(54,108,173)), null, Geometry.Parse("M 7,64 C 7,43 20,40 32,40 C 45,40 57,43 57,64 Z")));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(242,195,160)), null, Geometry.Parse("M26,35 L38,35 38,46 Q32,52 26,46 Z")));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(255,216,180)), null, new EllipseGeometry(new System.Windows.Point(32,26),13,16)));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(45,59,78)), null, Geometry.Parse("M18,28 C12,13 21,5 32,7 C44,3 51,16 46,27 L42,22 40,14 Q29,24 20,18 Z")));
        group.Children.Add(new GeometryDrawing(Brushes.White, null, Geometry.Parse("M23,43 L32,51 28,59 20,47 Z M41,43 L32,51 36,59 44,47 Z")));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(45,59,78)), null, new EllipseGeometry(new System.Windows.Point(27,27),1,1.4)));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(45,59,78)), null, new EllipseGeometry(new System.Windows.Point(37,27),1,1.4)));
        group.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(Color.FromRgb(189,116,100)),1), Geometry.Parse("M28,34 Q32,37 36,34")));
        var image = new DrawingImage(group); image.Freeze(); return image;
    }
    private static ImageSource FemaleImage()
    {
        var group=new DrawingGroup();
        void Shape(string color,string path)=>group.Children.Add(new GeometryDrawing(new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),null,Geometry.Parse(path)));
        void Oval(string color,double x,double y,double rx,double ry)=>group.Children.Add(new GeometryDrawing(new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),null,new EllipseGeometry(new System.Windows.Point(x,y),rx,ry)));
        group.Children.Add(new GeometryDrawing(new LinearGradientBrush(Color.FromRgb(252,233,240),Color.FromRgb(234,213,235),90),null,new EllipseGeometry(new System.Windows.Point(32,32),32,32)));
        Shape("#57414C","M15,35 C10,22 16,7 27,7 C41,2 51,13 50,29 L52,49 Q43,55 32,50 Q19,54 12,47 Z");
        Shape("#C97696","M7,64 C8,47 20,42 32,42 C45,42 56,47 57,64 Z");
        Shape("#F0BEA2","M26,35 L38,35 L38,46 Q32,51 26,46 Z");
        Oval("#FFD9BC",32,27,13,16);
        Shape("#57414C","M18,29 C13,18 21,7 31,8 C43,5 50,17 46,29 L42,23 L40,15 Q31,25 20,19 Z");
        Shape("#FFF9FA","M23,44 L32,50 L27,56 L20,48 Z M41,44 L32,50 L37,56 L44,48 Z");
        Oval("#493B47",27,28,1,1.4);Oval("#493B47",37,28,1,1.4);
        Oval("#EDADA9",23.5,32,2.1,.9);Oval("#EDADA9",40.5,32,2.1,.9);
        group.Children.Add(new GeometryDrawing(null,new Pen(new SolidColorBrush(Color.FromRgb(185,109,109)),1),Geometry.Parse("M28,35 Q32,38 36,35")));
        Shape("#E6AAC2","M43,15 Q46,11 48,15 Q49,18 46,18 Q42,18 43,15 Z");
        var image=new DrawingImage(group);image.Freeze();return image;
    }
    private static BitmapImage Read(string path)
    {
        var image = new BitmapImage();
        image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.DecodePixelWidth = 640; image.UriSource = new Uri(path); image.EndInit(); image.Freeze();
        return image;
    }
    public void Select(string path)
    {
        var image = Read(path);
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var temp = _filePath + ".tmp";
        try
        {
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(temp)) encoder.Save(stream);
            File.Move(temp, _filePath, true);
            _custom=true;Image = image;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public void Reset()
    {
        if (File.Exists(_filePath)) File.Delete(_filePath);
        _custom=false;Image = DefaultImage(IsFemale);
    }
}
