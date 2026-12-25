namespace DiagramEditor.Domain;

public enum ExportFormat { Png, Svg, Pdf }

public interface IExportStrategy
{
    ExportFormat Format { get; }
    Task ExportAsync(DiagramDocument document, Stream destination, CancellationToken cancellationToken = default);
}
