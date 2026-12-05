using OpenAHU.Desktop.Features.Services;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media.Effects;
namespace OpenAHU.Desktop.Features.Timetable;
public partial class TimetableView : UserControl
{
    public const int SectionCount = 13;
    private static readonly string[] Times = ["08:00–08:45", "08:50–09:35", "09:50–10:35", "10:40–11:25", "11:30–12:15", "14:00–14:45", "14:50–15:35", "15:50–16:35", "16:40–17:25", "17:30–18:15", "19:00–19:45", "19:50–20:35", "20:40–21:25"];
    public static string GetSectionTime(int section) => section >= 1 && section <= SectionCount ? Times[section - 1] : "时间未设置";
    public static int GetSectionRowIndex(int section) => section + (section - 1) / 5;
    private TimetableViewModel? _observed;
    private Popup? _colorPopup;
    private readonly List<Button> _cards=[];
    public TimetableView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Observe();
        Loaded += (_, _) => Observe();
        Unloaded += (_, _) => { if(_colorPopup is not null)_colorPopup.IsOpen=false;if (_observed is not null) _observed.PropertyChanged -= Changed; _observed = null; };
    }
    private void Couple_Click(object sender,RoutedEventArgs e)=>_observed?.ToggleCouple();
    private void Observe()
    {
        if (_observed is not null) _observed.PropertyChanged -= Changed;
        _observed = DataContext as TimetableViewModel;
        if (_observed is not null) _observed.PropertyChanged += Changed;
        Draw();
    }
    private void Changed(object? sender, PropertyChangedEventArgs e) {
        if(e.PropertyName is nameof(TimetableViewModel.Items) or nameof(TimetableViewModel.ColorsRevision))Draw();
        else if(e.PropertyName==nameof(TimetableViewModel.SelectedCourse))HighlightSelection();
        else if(e.PropertyName==nameof(TimetableViewModel.IsEditing)&&_observed?.IsEditing==true&&_colorPopup is not null)_colorPopup.IsOpen=false;
    }
    private void HighlightSelection(){foreach(var button in _cards)if(button.Tag is CourseRow course)button.BorderBrush=course.Data.Id==_observed?.SelectedCourse?.Data.Id?Brush(_observed.GetColor(course).Accent):Brushes.Transparent;}
    private void OpenColorPicker(Button anchor,CourseRow course){
        if(_observed is null||!_observed.IsIdle||_observed.IsEditing)return;
        if(_colorPopup is not null)_colorPopup.IsOpen=false;
        var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,VerticalOffset=2,StaysOpen=false,AllowsTransparency=true,PopupAnimation=PopupAnimation.Fade};
        popup.Child=BuildColorPickerContent(course,()=>popup.IsOpen=false);_colorPopup=popup;popup.IsOpen=true;
    }
    internal FrameworkElement BuildColorPickerContent(CourseRow course,Action close){
        var vm=_observed??throw new InvalidOperationException("课表尚未加载");
        var border=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(15),BorderBrush=Brush("#DDE8F1"),BorderThickness=new Thickness(1),Padding=new Thickness(18),Margin=new Thickness(12),Width=326,Effect=new DropShadowEffect{Color=Colors.DarkSlateGray,Opacity=.16,BlurRadius=18,ShadowDepth=4}};
        border.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/OpenAHU.Desktop.Features;component/Common/FeatureStyles.xaml",UriKind.Relative)});
        border.SetValue(TextElement.FontFamilyProperty,new FontFamily("Microsoft YaHei UI"));
        var content=new StackPanel();content.Children.Add(new TextBlock{Text="课程配色",FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Brush("#173F5D")});
        content.Children.Add(new TextBlock{Text=DisplayCourseName(course.Name),FontSize=12,Foreground=Brush("#7890A4"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,12)});
        var selector=new CourseColorSelector{SelectedColor=vm.GetColor(course)};
        selector.ColorChosen+=async(_,_)=>{if(selector.SelectedColor is {} color){close();await vm.SetCourseColorAsync(course,color);}};
        content.Children.Add(selector);
        var typography=vm.GetTypography(course);
        content.Children.Add(new TextBlock{Text="课程文字",FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brush("#47677E"),Margin=new Thickness(0,16,0,10)});
        var fontRow=new StackPanel{Orientation=Orientation.Horizontal};fontRow.Children.Add(new TextBlock{Text="字号",FontSize=12,Foreground=Brush("#7890A4"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)});
        var size=new ComboBox{ItemsSource=new double[]{10,11,12,13,14,15,16,18,20,22},SelectedItem=typography.Size,Width=106,MinHeight=34,FontSize=13};
        size.SelectionChanged+=async(_,_)=>{if(size.SelectedItem is double value){close();await vm.SetTypographyAsync(course,typography with{Size=value});}};fontRow.Children.Add(size);content.Children.Add(fontRow);
        var ink=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};ink.Children.Add(new TextBlock{Text="字色",FontSize=12,Foreground=Brush("#7890A4"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)});
        foreach(var (color,label) in new[]{("#163B55","深蓝"),("#384454","墨灰"),("#176C72","湖青"),("#775269","玫棕")}){
            var option=new Button{Content="A",Background=Brush(color),Foreground=Brushes.White,Width=34,Height=32,FontSize=16,Padding=new Thickness(0),Margin=new Thickness(0,0,8,0),ToolTip=label};option.Click+=async(_,_)=>{close();await vm.SetTypographyAsync(course,typography with{Color=color});};ink.Children.Add(option);
        }
        content.Children.Add(ink);
        var footer=new Grid{Margin=new Thickness(0,12,0,0)};footer.ColumnDefinitions.Add(new ColumnDefinition());footer.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        footer.Children.Add(new TextBlock{Text="选择后自动保存",FontSize=11,Foreground=Brush("#8CA0B0"),VerticalAlignment=VerticalAlignment.Center});
        var edit=new Button{Content="编辑课程",Background=Brush("#EDF5FB"),Foreground=Brush("#3D7194"),Padding=new Thickness(13,7,13,7),Margin=new Thickness(0)};
        edit.Visibility=vm.IsPartner(course)?Visibility.Collapsed:Visibility.Visible;
        edit.Click+=(_,_)=>{close();vm.SelectedCourse=course;if(vm.EditCommand.CanExecute(null))vm.EditCommand.Execute(null);};Grid.SetColumn(edit,1);footer.Children.Add(edit);content.Children.Add(footer);border.Child=content;return border;
    }
    private static string DisplayCourseName(string name)=>System.Text.RegularExpressions.Regex.Replace(name,@"^(?:男生|女生)\s*[:：]\s*","");
    private static SolidColorBrush Brush(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    private void Draw()
    {
        _cards.Clear();ScheduleGrid.Children.Clear(); ScheduleGrid.RowDefinitions.Clear(); ScheduleGrid.ColumnDefinitions.Clear();
        ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
        for (var day = 0; day < 7; day++) ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var count = SectionCount;
        ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        for (var section = 1; section <= count; section++)
        {
            if (section > 1 && (section - 1) % 5 == 0)
                ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
            ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 60 });
        }
        string[] days = ["节次", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六", "星期日"];
        var slots=new Dictionary<(int Row,int Column),StackPanel>();
        for (var row = 0; row <= count; row++)
        for (var col = 0; col < 8; col++)
        {
            var cell = new Border { BorderBrush = Brush("#CCDDE9"), BorderThickness = new Thickness(0, 0, 1, 1), Background = Brush(row == 0 ? "#E3F2FC" : "#FCFEFF") };
            if (row == 0) cell.Child = new TextBlock { Text = days[col], FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            else if (col == 0)
            {
                var label = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new TextBlock { Text = $"第{row}节", FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
                label.Children.Add(new TextBlock { Text = GetSectionTime(row), FontSize = 11.5, Foreground = Brush("#61798D"), Margin = new Thickness(0,6,0,0), HorizontalAlignment = HorizontalAlignment.Center });
                cell.Child = label;
            }
            else if(row>0&&col>0){var slot=new StackPanel();slots[(row,col)]=slot;cell.Child=slot;}
            Grid.SetRow(cell, row == 0 ? 0 : GetSectionRowIndex(row)); Grid.SetColumn(cell, col); ScheduleGrid.Children.Add(cell);
        }
        foreach (var (section, label, time) in new[] { (6, "下午", "14:00–18:15"), (11, "晚间", "19:00–21:25") })
        {
            var strip = new Border { Background = Brush("#F0F6FB"), BorderBrush = Brush("#DFE9F2"), BorderThickness = new Thickness(0, 1, 0, 1), Tag = "SectionDivider" };
            var band = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            band.Children.Add(new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brush("#567B98") });
            band.Children.Add(new TextBlock { Text = time, FontSize = 10.5, Foreground = Brush("#8299AD"), Margin = new Thickness(14, 0, 0, 0) });
            strip.Child = band;
            Grid.SetRow(strip, GetSectionRowIndex(section) - 1); Grid.SetColumnSpan(strip, 8); ScheduleGrid.Children.Add(strip);
        }
        if (_observed is null) return;
        var all=_observed.DisplayItems;
        for(int day=1;day<=7;day++){
            string Key(CourseRow c)=>$"{_observed.IsPartner(c)}|{c.Name}|{c.Teacher}|{c.Location}";
            CourseRow[] At(int section)=>all.Where(c=>((int)c.Data.DayOfWeek+6)%7+1==day&&c.Data.StartSection<=section&&c.Data.EndSection>=section).GroupBy(Key).Select(g=>g.First()).OrderBy(c=>_observed.IsMale(c)?0:1).ThenBy(Key).ToArray();
            for(int section=1;section<=SectionCount;){var courses=At(section);if(courses.Length==0){section++;continue;}var end=section;while(end<SectionCount&&end!=5&&end!=10&&At(end+1).Select(Key).Order().SequenceEqual(courses.Select(Key).Order()))end++;
                var block=new Grid{Margin=new Thickness(0)};block.RowDefinitions.Add(new RowDefinition());
                if(_observed.IsCoupleMode){
                    var conflict=courses.Any(_observed.IsMale)&&courses.Any(c=>!_observed.IsMale(c));
                    if(conflict){
                        block.Margin=new Thickness(3);
                        block.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                        block.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                        block.SizeChanged+=(_,_)=>block.Clip=new RectangleGeometry(new Rect(0,0,block.ActualWidth,block.ActualHeight),7,7);
                        for(int side=0;side<2;side++){
                            var lane=new Grid();var sameSide=courses.Where(c=>_observed.IsMale(c)==(side==0)).ToArray();
                            for(int i=0;i<sameSide.Length;i++){
                                lane.RowDefinitions.Add(new RowDefinition());
                                var card=CreateCard(sameSide[i],false,true,side==1);Grid.SetRow(card,i);lane.Children.Add(card);
                            }
                            Grid.SetColumn(lane,side);block.Children.Add(lane);
                        }
                        var heart=new TextBlock{Text="♥",FontSize=17,Foreground=Brush("#E34E68"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,4),IsHitTestVisible=false,Tag="ConflictHeart"};Grid.SetColumnSpan(heart,2);Panel.SetZIndex(heart,1);block.Children.Add(heart);
                    }else{
                        for(int i=0;i<courses.Length;i++){block.ColumnDefinitions.Add(new ColumnDefinition());var card=CreateCard(courses[i]);Grid.SetColumn(card,i);block.Children.Add(card);}
                    }
                }
                else if(courses.Length==1)block.Children.Add(CreateCard(courses[0]));else {var stack=new StackPanel();foreach(var c in courses)stack.Children.Add(CreateCard(c));block.Children.Add(stack);}
                Grid.SetRow(block,GetSectionRowIndex(section));Grid.SetRowSpan(block,GetSectionRowIndex(end)-GetSectionRowIndex(section)+1);Grid.SetColumn(block,day);ScheduleGrid.Children.Add(block);section=end+1;
            }
        }
        HighlightSelection();
    }
    private Button CreateCard(CourseRow course,bool individualHeart=true,bool joined=false,bool hideAccent=false){
                var palette=_observed!.GetColor(course);var typography=_observed.GetTypography(course);
                var button = new Button { Tag=course,BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,Background = Brush(palette.Fill), Foreground = Brush(typography.Color), Padding = new Thickness(0), Margin = new Thickness(3), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Template = (ControlTemplate)FindResource("CourseCardTemplate"), Cursor = System.Windows.Input.Cursors.Hand, MinHeight=54, ToolTip = $"{DisplayCourseName(course.Name)}\n{course.Location}\n{course.Teacher}\n{course.Sections}\n上课周次：{course.Weeks}" };
                if(joined){button.Margin=new Thickness(0);button.BorderThickness=new Thickness(0);button.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Stretch'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.9'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");}
                var lines = new StackPanel();
                var content = new Grid();
                content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(hideAccent?0:4) });
                content.ColumnDefinitions.Add(new ColumnDefinition());
                if(!hideAccent)content.Children.Add(new Border { Background = Brush(palette.Accent), CornerRadius = new CornerRadius(4,0,0,4), Margin = new Thickness(0) });
                Grid.SetColumn(lines,1); lines.Margin = new Thickness(8,4,5,joined?26:4); content.Children.Add(lines);
                lines.Children.Add(new TextBlock { Text = DisplayCourseName(course.Name),Foreground=Brush(typography.Color), FontSize = typography.Size, LineHeight = typography.Size+4, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                lines.Children.Add(new TextBlock { Text = course.Location,Foreground=Brush(typography.Color), FontSize = Math.Max(10,typography.Size-1.5), LineHeight = typography.Size+2, TextWrapping=TextWrapping.Wrap });
                lines.Children.Add(new TextBlock { Text = course.Teacher,Foreground=Brush(typography.Color), FontSize = Math.Max(10,typography.Size-1.5), LineHeight = typography.Size+2,TextWrapping=TextWrapping.Wrap });
                if(_observed.IsCoupleMode&&individualHeart){var wrap=new DockPanel();var heart=new TextBlock{Text="♥",Foreground=Brush(_observed.IsMale(course)?"#D67D9D":"#499FE9"),FontSize=16,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,4)};DockPanel.SetDock(heart,Dock.Bottom);wrap.Children.Add(heart);wrap.Children.Add(content);button.Content=wrap;}else button.Content=content;
                button.Click += (_, _) => { _observed.SelectedCourse = course;OpenColorPicker(button,course); };
                button.MouseDoubleClick += (_, _) => { if(_colorPopup is not null)_colorPopup.IsOpen=false;_observed.SelectedCourse = course; if (_observed.EditCommand.CanExecute(null)) _observed.EditCommand.Execute(null); };
                _cards.Add(button);return button;

    }
}



