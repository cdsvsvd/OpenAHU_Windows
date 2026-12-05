using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace OpenAHU.Desktop.Features.Grades;
public partial class GradesView : UserControl
{
 private Window? _window;
 public GradesView(){InitializeComponent();Loaded+=(_,_)=>{_window=Window.GetWindow(this);if(_window is not null)_window.PreviewMouseDown+=Outside_Click;};Unloaded+=(_,_)=>{if(_window is not null)_window.PreviewMouseDown-=Outside_Click;_window=null;};}
 private void Outside_Click(object sender,MouseButtonEventArgs e){var grid=FindGrid(this);if(grid is null)return;for(var node=e.OriginalSource as DependencyObject;node is not null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node)){if(node is DataGridRow row&&ItemsControl.ItemsControlFromItemContainer(row)==grid)return;}grid.UnselectAll();grid.UnselectAllCells();grid.SelectedItem=null;}
 private static DataGrid? FindGrid(DependencyObject node){if(node is DataGrid grid)return grid;for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var found=FindGrid(VisualTreeHelper.GetChild(node,i));if(found is not null)return found;}return null;}
}
