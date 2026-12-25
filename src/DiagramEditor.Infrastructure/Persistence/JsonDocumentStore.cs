using System.Text.Json;
using System.Text.Json.Serialization;
using DiagramEditor.Domain;

namespace DiagramEditor.Infrastructure.Persistence;

public interface IDocumentStore
{
    Task SaveAsync(DiagramDocument document, Stream destination, CancellationToken cancellationToken = default);
    Task<DiagramDocument> LoadAsync(Stream source, CancellationToken cancellationToken = default);
}

public sealed class JsonDocumentStore : IDocumentStore
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General)
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public Task SaveAsync(DiagramDocument document, Stream destination, CancellationToken cancellationToken = default) =>
        JsonSerializer.SerializeAsync(destination, document, Options, cancellationToken);

    public async Task<DiagramDocument> LoadAsync(Stream source, CancellationToken cancellationToken = default)
    {
        var doc = await JsonSerializer.DeserializeAsync<DiagramDocument>(source, Options, cancellationToken)
            ?? throw new InvalidDataException("Пустой файл.");
        if (doc.FormatVersion != 1 || doc.Elements == null || doc.Connectors == null ||
            doc.Canvas == null || doc.Canvas.GridStep is < 1 or > 10000)
            throw new InvalidDataException("Неизвестный формат или неверные настройки схемы.");
        var ids = new HashSet<Guid>();
        static bool Valid(StrokeStyle? stroke) => stroke is { Width: >= 0 and <= 200 } && Enum.IsDefined(stroke.Pattern);
        foreach (var item in doc.EnumerateElements())
            if (item == null || !ids.Add(item.Id) || item is Shape s &&
                (s.Style == null || !Valid(s.Style.Stroke) || s.Text == null || s.Style.FontSize is <= 0 or > 1000))
                throw new InvalidDataException("Повреждённая фигура или повторяющийся идентификатор.");
        foreach (var c in doc.Connectors)
            if (c == null || !ids.Contains(c.Source.ElementId) || !ids.Contains(c.Target.ElementId)
                || !Valid(c.Stroke) || !Enum.IsDefined(c.Source.Side) || !Enum.IsDefined(c.Target.Side)
                || !Enum.IsDefined(c.Routing) || !Enum.IsDefined(c.StartHead) || !Enum.IsDefined(c.EndHead))
                throw new InvalidDataException("Некорректное соединение.");
        return doc;
    }
}
