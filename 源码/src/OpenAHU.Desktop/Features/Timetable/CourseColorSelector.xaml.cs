using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace OpenAHU.Desktop.Features.Timetable;

public partial class CourseColorSelector:UserControl
{
    public static readonly DependencyProperty SelectedColorProperty=DependencyProperty.Register(nameof(SelectedColor),typeof(CourseColorChoice),typeof(CourseColorSelector),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public static readonly DependencyProperty ColumnsProperty=DependencyProperty.Register(nameof(Columns),typeof(int),typeof(CourseColorSelector),new PropertyMetadata(4));
    public CourseColorChoice? SelectedColor{get=>(CourseColorChoice?)GetValue(SelectedColorProperty);set=>SetValue(SelectedColorProperty,value);}
    public int Columns{get=>(int)GetValue(ColumnsProperty);set=>SetValue(ColumnsProperty,value);}
    public event EventHandler? ColorChosen;
    public CourseColorSelector()=>InitializeComponent();
    private void Palette_Click(object sender,MouseButtonEventArgs e){
        var node=e.OriginalSource as DependencyObject;
        while(node is not null&&node is not ListBoxItem){node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);}
        if(node is ListBoxItem&&SelectedColor is not null)ColorChosen?.Invoke(this,EventArgs.Empty);
    }
    private void Palette_KeyUp(object sender,KeyEventArgs e){if((e.Key==Key.Enter||e.Key==Key.Space)&&SelectedColor is not null){ColorChosen?.Invoke(this,EventArgs.Empty);e.Handled=true;}}
}

