namespace Gozcu.Detection;

public static class KnownTrustedPublishers
{
    public static IReadOnlySet<string> Publishers { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft Corporation",
        "Microsoft Windows",
        "Google LLC",
        "Apple Inc.",
        "Zoom Video Communications, Inc.",
        "OBS Project",
        "Logitech Inc.",
        "Grammarly, Inc.",
        "Discord Inc."   // GOZ-32: yanlış alarm denemesi (imza geçerli, yayıncı CN=Discord Inc.)
    };

    public static IReadOnlySet<string> LegitimateTools { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "osk.exe",
        "TabTip.exe",
        "Zoom.exe",
        "ms-teams.exe",
        "obs64.exe",
        "Grammarly.Desktop.exe"
    };

    public static bool IsKnownPublisher(string? publisher) =>
        !string.IsNullOrWhiteSpace(publisher) && Publishers.Contains(publisher.Trim());

    public static bool IsLegitimateTool(string? processOrFileName) =>
        !string.IsNullOrWhiteSpace(processOrFileName) && LegitimateTools.Contains(Path.GetFileName(processOrFileName.Trim()));
}
