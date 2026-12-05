using System.IO;
using OpenAHU.Desktop.Features.Common;
using OpenAHU.Desktop.Features.Services;
namespace OpenAHU.Desktop.Features.Resources;
public sealed class ResourceViewModel(IFeatureApi api,string? baseFolder=null):PageViewModel(api)
{
 private ResourceStore? _store;private string _current="";private ResourceEntry[] _items=[];
 public ResourceEntry[] Items{get=>_items;private set=>Set(ref _items,value);}
 public string CurrentPath=>_current;
 public string DisplayPath=>_store is null?"资源库":"资源库"+(_current==_store.Root?"":" / "+Path.GetRelativePath(_store.Root,_current).Replace('\\','/'));
 public bool CanGoUp=>_store is not null&&_current!=_store.Root;
 public bool CanUpload=>CanGoUp;
 public bool IsEmpty=>Items.Length==0;
 public override Task RefreshAsync()=>RunAsync(async ct=>{if(_store is null){var profile=await Api.GetProfileAsync(ct);_store=new ResourceStore(profile.Account??profile.StudentNumber??profile.Id,baseFolder);_current=_store.Root;}Reload();});
 private void Reload(){if(_store is null)return;Items=_store.List(_current);Changed(nameof(DisplayPath));Changed(nameof(CanGoUp));Changed(nameof(CanUpload));Changed(nameof(IsEmpty));}
 public void Go(string path){try{if(_store is null)return;_current=_store.Validate(path);Reload();Error="";Notice="";}catch(Exception e){Error=e.Message;}}
 public void Up(){if(CanGoUp)Go(Path.GetDirectoryName(_current)!);}
 public void Home(){if(_store is not null)Go(_store.Root);}
 public void NewFolder(string name){try{_store?.CreateFolder(_current,name);Reload();Error="";}catch(Exception e){Error=e.Message;}}
 public void Rename(ResourceEntry item,string name){try{_store?.RenameFolder(item.FullPath,name);Reload();Error="";}catch(Exception e){Error=e.Message;}}
 public Task UploadAsync(string[] sources)=>RunAsync(async ct=>{if(_store is null||!CanGoUp)return;await Task.Run(()=>{foreach(var source in sources){ct.ThrowIfCancellationRequested();_store.Upload(_current,source);}},ct);Reload();Notice=$"已上传 {sources.Length} 个文件。";});
 public string SafePath(ResourceEntry item)=>_store?.Validate(item.FullPath)??throw new IOException("资源库尚未加载。");
 public void Report(string text)=>Error=text;
}
