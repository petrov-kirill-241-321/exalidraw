namespace DiagramEditor.Domain;

public sealed record CanvasSettings(
    bool ShowGrid = true,
    bool SnapToGrid = true,
    bool SmartGuides = true,
    double GridStep = 20);
