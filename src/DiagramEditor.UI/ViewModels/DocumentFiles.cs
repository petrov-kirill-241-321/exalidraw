using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using DiagramEditor.Application.Tools;
using DiagramEditor.Domain;
using DiagramEditor.Infrastructure.Export;
using DiagramEditor.Infrastructure.Persistence;

namespace DiagramEditor.UI;

public partial class MainWindowViewModel
{
    private readonly JsonDocumentStore store = new();
    private readonly IStorageProvider? storage;
    private readonly string snapshot;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Func<Task<bool>>? confirmDiscard;
    private object? savedRevision;
    private object? lastRevision;
    private bool recovered;
    public bool IsDirty => recovered || !ReferenceEquals(savedRevision,History.UndoStack.FirstOrDefault());
    private string? path;
    private bool pending;

    public MainWindowViewModel(IStorageProvider? storage = null, string? recoveryPath = null, Func<Task<bool>>? confirmDiscard = null)
    {
        this.storage = storage;
        this.confirmDiscard = confirmDiscard;
        snapshot = recoveryPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DiagramEditor","session.json");
        timer.Tick += (_,_) => FlushSnapshot();
    }

    private void ScheduleSnapshot()
    {
        if (storage == null) return;
        var revision = History.UndoStack.FirstOrDefault();
        if (ReferenceEquals(revision,lastRevision)) return;
        lastRevision = revision;
        pending = true;
        timer.Stop();
        timer.Start();
    }

    public void FlushSnapshot()
    {
        timer.Stop();
        if (!pending) return;
        if (Tools.Dragging) { timer.Start(); return; }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(snapshot)!);
            using var buffer = new MemoryStream();
            store.SaveAsync(Document,buffer).GetAwaiter().GetResult();
            WriteAtomic(snapshot,buffer.ToArray());
            pending = false;
        }
        catch (Exception ex) { Status = "Автосохранение: "+ex.Message; }
    }

    private static void WriteAtomic(string file, byte[] bytes)
    {
        string temp = file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(temp,bytes);
            File.Move(temp,file,true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private void Replace(DiagramDocument doc,string? file,string? demoName = null)
    {
        Tools.Cancel();
        FlushSnapshot();
        Tools = new ToolStateMachine(doc);
        path = file;
        DocumentName = demoName ?? (file == null ? "Без названия" : Path.GetFileName(file));
        lastRevision = savedRevision = null;
        recovered = file == null && demoName == null && doc.Elements.Count > 0;
        if (doc.Elements.Count > 0) Fit();
        Refresh();
        FocusCanvas?.Invoke();
    }

    [RelayCommand]
    public async Task FileActionAsync(string action)
    {
        try
        {
            Tools.Cancel();
            bool demo = action is "demo1" or "demo2" or "demo3";
            if ((demo || action is "new" or "open" or "recover") && IsDirty && confirmDiscard != null && !await confirmDiscard())
                return;
            if (demo)
            {
                await using var resource = typeof(MainWindowViewModel).Assembly
                    .GetManifestResourceStream($"DiagramEditor.UI.Demos.{action}.json")
                    ?? throw new FileNotFoundException("Демонстрационная схема не найдена.");
                Replace(await store.LoadAsync(resource), null, $"Демо {action[^1]}");
                Status = "Пример открыт. Сохраните изменения в свой файл.";
                return;
            }
            if (action == "new") { Replace(new(),null); return; }
            if (action is "open" or "recover")
            {
                string? source = snapshot;
                if (action == "open")
                {
                    if (storage == null) return;
                    var files = await storage.OpenFilePickerAsync(new()
                    {
                        Title = "Открыть схему", AllowMultiple = false,
                        FileTypeFilter = [new FilePickerFileType("Схема JSON") { Patterns = ["*.json"] }]
                    });
                    source = files.FirstOrDefault()?.TryGetLocalPath();
                    if (source == null) return;
                }
                else if (!File.Exists(snapshot)) { Status = "Автосохранений пока нет"; return; }
                await using var input = File.OpenRead(source);
                var loaded = await store.LoadAsync(input);
                Replace(loaded,action == "open" ? source : null);
                Status = action == "open" ? "Схема открыта" : "Автосохранение восстановлено";
                return;
            }

            var json = action is "save" or "saveAs";
            var ext = json ? "json" : action;
            string? destination = action == "save" ? path : null;
            if (destination == null)
            {
                if (storage == null) return;
                var file = await storage.SaveFilePickerAsync(new()
                {
                    Title = json ? "Сохранить схему" : "Экспорт схемы",
                    SuggestedFileName = Path.GetFileNameWithoutExtension(path ?? "Схема")+"."+ext,
                    DefaultExtension = ext,
                    FileTypeChoices = [new FilePickerFileType(ext.ToUpperInvariant()) { Patterns = ["*."+ext] }]
                });
                if (file == null) return;
                destination = file.TryGetLocalPath() ?? throw new IOException("Выберите локальный файл.");
            }
            using var output = new MemoryStream();
            if (json) await store.SaveAsync(Document,output);
            else
            {
                IExportStrategy exporter = action switch
                {
                    "png" => new PngExportStrategy(),
                    "svg" => new SvgExportStrategy(),
                    "pdf" => new PdfExportStrategy(),
                    _ => throw new ArgumentException("Неизвестный формат")
                };
                await exporter.ExportAsync(Document,output);
            }
            WriteAtomic(destination,output.ToArray());
            if (json)
            {
                path = destination;
                DocumentName = Path.GetFileName(path);
                savedRevision = History.UndoStack.FirstOrDefault();
                recovered = false;
            }
            Status = "Сохранено: "+destination;
        }
        catch (Exception e) { Status = "Ошибка файла: "+e.Message; }
    }
}
