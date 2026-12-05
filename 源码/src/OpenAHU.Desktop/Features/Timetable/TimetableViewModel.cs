using System.Windows.Input;
using OpenAHU.Contracts.Dtos;
using OpenAHU.Desktop.Features.Common;
using OpenAHU.Desktop.Features.Services;

namespace OpenAHU.Desktop.Features.Timetable;

public sealed record CourseRow(CourseDto Data)
{
    public string Name => Data.Name;
    public string Teacher => string.IsNullOrWhiteSpace(Data.Teacher) ? "未填写" : Data.Teacher;
    public string Location => string.IsNullOrWhiteSpace(Data.Location) ? "地点未公布" : Data.Location;
    public string DayText => CourseEditorViewModel.Days.First(d => d.Value == Data.DayOfWeek).Name;
    public string Sections => $"{Data.StartSection}–{Data.EndSection} 节";
    public string Weeks => string.Join(", ", Data.WeekNumbers);
}

public sealed class TimetableViewModel : TermPageViewModel
{
    private CourseRow[] _rows = [];
    private CourseRow[] _items = [];
    private CourseRow? _selectedCourse;
    private CourseEditorViewModel? _editor;
    private int _week = 1;
    private bool _showAll;
    private bool _hasLoaded;
    public TimetableViewModel(IFeatureApi api) : base(api)
    {
        NewCommand = new(BeginNew, () => IsIdle && SelectedTerm is not null && Editor is null);
        EditCommand = new(BeginEdit, () => IsIdle && SelectedCourse is not null && !IsPartner(SelectedCourse) && Editor is null);
        CancelEditCommand = new(() => { Editor = null; Error = ""; }, () => IsIdle && Editor is not null);
        SaveCommand = new(SaveAsync, ShowError, () => IsIdle && Editor is not null);
    }
    public CourseRow[] Items { get => _items; private set => Set(ref _items, value); }
    public CourseRow? SelectedCourse { get => _selectedCourse; set { if (Set(ref _selectedCourse, value)) CommandManager.InvalidateRequerySuggested(); } }
    public CourseEditorViewModel? Editor
    {
        get => _editor;
        private set { Set(ref _editor, value); Changed(nameof(IsEditing)); Changed(nameof(CanChangeFilters)); CommandManager.InvalidateRequerySuggested(); }
    }
    public bool IsEditing => Editor is not null;
    public bool CanChangeFilters => Editor is null;
    public int[] Weeks => SelectedTerm is null ? [] : Enumerable.Range(1, SelectedTerm.WeekCount).ToArray();
    public int SelectedWeek
    {
        get => _week;
        set { if (value >= 1 && value <= (SelectedTerm?.WeekCount ?? 1) && Set(ref _week, value)) Filter(); }
    }
    public bool ShowAllWeeks { get => _showAll; set { if (Set(ref _showAll, value)) Filter(); } }
    public ActionCommand NewCommand { get; }
    public ActionCommand EditCommand { get; }
    public ActionCommand CancelEditCommand { get; }
    public AsyncCommand SaveCommand { get; }
    public event EventHandler? CoupleRequested;
    private CourseDto[] _partner=[];private DateOnly _partnerStart;private bool _couple;private bool _selfMale=true;
    private readonly Dictionary<string,CourseColorChoice> _coupleColors=[];
    public bool IsCoupleMode=>_couple;
    public string CoupleButtonText=>_couple?"返回原模式":"情侣模式";
    public bool IsPartner(CourseRow c)=>c.Data.Id.StartsWith("partner-",StringComparison.Ordinal);
    public bool IsMale(CourseRow c)=>IsPartner(c)?!_selfMale:_selfMale;
    public void ToggleCouple(){if(_couple){_couple=false;_partner=[];_coupleColors.Clear();SelectedCourse=null;Changed(nameof(CoupleButtonText));_colorsRevision++;Changed(nameof(ColorsRevision));}else CoupleRequested?.Invoke(this,EventArgs.Empty);}
    public void DisableCouple(){if(_couple)ToggleCouple();}
    public void EnableCouple(CourseDto[] courses,DateOnly partnerStart,bool selfMale){_partner=courses.Select(c=>c with{Id=c.Id.StartsWith("partner-",StringComparison.Ordinal)?c.Id:"partner-"+c.Id}).ToArray();_partnerStart=partnerStart;_selfMale=selfMale;_couple=true;_coupleColors.Clear();SelectedCourse=null;Changed(nameof(CoupleButtonText));_colorsRevision++;Changed(nameof(ColorsRevision));}
    public CourseRow[] DisplayItems=>Items.Concat(!_couple||SelectedTerm is null?[]:_partner.Where(c=>ShowAllWeeks||c.WeekNumbers.Contains((SelectedTerm.StartDate.AddDays((SelectedWeek-1)*7).DayNumber-_partnerStart.DayNumber)/7+1)).Select(c=>new CourseRow(c))).ToArray();
    private readonly Dictionary<string,string> _memoryColors=new();
    private int _colorsRevision;
    public int ColorsRevision=>_colorsRevision;
    public CourseColorChoice GetColor(CourseRow course)=>_couple?(_coupleColors.GetValueOrDefault(course.Data.Id)??CoursePalette.Choices.Single(c=>c.Key==(IsMale(course)?"blue":"rose"))):CoursePalette.Resolve(Api is ICourseAppearanceApi appearance?appearance.GetColor(course.Data):_memoryColors.GetValueOrDefault(course.Data.Id),course.Data.DayOfWeek);
    private readonly Dictionary<string,CourseTypography> _typography=[];
    public CourseTypography GetTypography(CourseRow course)=>Api is ICourseTypographyApi typography?typography.GetTypography(course.Data):_typography.GetValueOrDefault(course.Data.Id)??new();
    public Task SetTypographyAsync(CourseRow course,CourseTypography style)=>RunAsync(async ct=>{
        if(Api is ICourseTypographyApi typography)await typography.SetTypographyAsync(course.Data,style,ct);else _typography[course.Data.Id]=style;
        _colorsRevision++;Changed(nameof(ColorsRevision));Notice="课程文字样式已保存。";
    });
    private async Task PersistColorAsync(CourseDto course,CourseColorChoice color,CancellationToken ct){
        if(Api is ICourseAppearanceApi appearance)await appearance.SetColorAsync(course,color.Key,ct);
        else _memoryColors[course.Id]=color.Key;
        _colorsRevision++;Changed(nameof(ColorsRevision));
    }
    public Task SetCourseColorAsync(CourseRow course,CourseColorChoice color)=>RunAsync(async ct=>{
        if(_couple){_coupleColors[course.Data.Id]=color;_colorsRevision++;Changed(nameof(ColorsRevision));}else await PersistColorAsync(course.Data,color,ct);Notice="课程配色已保存。";
    });

    protected override void TermChanged()
    {
        Editor = null;
        _week = SelectedTerm is null ? 1 : Math.Clamp((int)Math.Floor((DateOnly.FromDateTime(DateTime.Today).DayNumber - SelectedTerm.StartDate.DayNumber) / 7.0) + 1, 1, SelectedTerm.WeekCount);
        Changed(nameof(Weeks));
        Changed(nameof(SelectedWeek));
    }
    protected override void ClearRows() { _hasLoaded = false; _rows = []; Items = []; SelectedCourse = null; }
    protected override async Task LoadTermAsync(TermDto term, CancellationToken ct)
    {
        var items = await Api.GetCoursesAsync(term.Id, ct);
        ct.ThrowIfCancellationRequested();
        _rows = items.Select(course => new CourseRow(course)).ToArray();
        _hasLoaded = true;
        Changed(nameof(Weeks));
        if (_week > term.WeekCount) SelectedWeek = term.WeekCount;
        Filter();
    }
    private void Filter()
    {
        var selectedId = SelectedCourse?.Data.Id;
        Items = _rows.Where(r => ShowAllWeeks || r.Data.WeekNumbers.Contains(SelectedWeek))
            .OrderBy(r => ((int)r.Data.DayOfWeek + 6) % 7)
            .ThenBy(r => r.Data.StartSection).ThenBy(r => r.Data.Name).ToArray();
        SelectedCourse = Items.FirstOrDefault(r => r.Data.Id == selectedId);
        Notice = _hasLoaded && Items.Length == 0 ? (ShowAllWeeks ? "本学期暂无课程，可新增本地课程。" : "本周暂无课程，可切换周次或查看全部课程。") : "";
    }
    public void BeginNew()
    {
        if (IsBusy || SelectedTerm is null || Editor is not null) return;
        Error = "";
        Notice = "";
        Editor = new(SelectedTerm, SelectedWeek);
    }
    public void BeginEdit()
    {
        if (IsBusy || SelectedTerm is null || SelectedCourse is null || IsPartner(SelectedCourse) || Editor is not null) return;
        Error = "";
        Notice = "";
        Editor = new(SelectedTerm, SelectedWeek, SelectedCourse.Data){SelectedColor=GetColor(SelectedCourse)};
    }
    public Task SaveAsync()
    {
        if (IsBusy || Editor is null) return Task.CompletedTask;
        var editor = Editor;
        if (!editor.TryCreateRequest(out var request, out var validation)) { Error = validation; return Task.CompletedTask; }
        return RunAsync(async ct =>
        {
            CourseDto saved;
            try
            {
                saved = editor.Id is null ? await Api.CreateCourseAsync(request!, ct) : await Api.UpdateCourseAsync(editor.Id, request!, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                Error = ErrorText(ex);
                if (ex is not FeatureApiException and not FeatureDataException)
                {
                    // A timeout can occur after commit. Avoid accidental duplicate POST on another click.
                    Editor = null;
                    Error += " 保存结果尚未确认，请先刷新课程列表核对，再决定是否重新编辑。";
                }
                return;
            }
            ct.ThrowIfCancellationRequested();
            Editor = null; // confirmed write must never be submitted twice if the follow-up GET fails
            var colorSaved=true;
            try{await PersistColorAsync(saved,editor.SelectedColor,ct);}
            catch(Exception ex) when(ex is not OperationCanceledException){colorSaved=false;}
            try
            {
                await LoadTermAsync(editor.Term, ct);
                SelectedWeek = saved.WeekNumbers.FirstOrDefault(1);
                SelectedCourse = Items.FirstOrDefault(c => c.Data.Id == saved.Id);
                Notice = colorSaved?"保存成功，课程与配色已更新。":"课程已保存，配色未保存成功，请重新选择颜色。";
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                ClearRows();
                Notice = "课程保存成功。";
                Error = ErrorText(ex) + " 列表刷新失败，请点击刷新，勿重复新增。";
            }
        });
    }
}

