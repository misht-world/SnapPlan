namespace SnapPlan.App;

/// <summary>All user-visible UI text, in one place.</summary>
internal static class Strings
{
    public const string AppName = "SnapPlan";

    public const string MenuCapture = "Capture";
    public const string MenuSettings = "Settings…";
    public const string MenuExit = "Exit";
    public const string MenuStartWithWindows = "Start with Windows";
    public const string AutostartFailed = "Could not change \"Start with Windows\". See the log for details.";

    public static string TrayToolTip(string hotkey) => $"SnapPlan — {hotkey}";

    public const string CaptureFailed = "Could not capture the screen. See the log for details.";

    public const string CopyFailed = "Could not copy the image to the clipboard. Another app may be holding it.";

    public static string HotkeyInUse(string hotkey) =>
        $"{hotkey} is already used by another app. Choose another one in Settings.";

    public static string HotkeyInvalid(string text, string fallback) =>
        $"Hotkey \"{text}\" in settings is not valid. Using {fallback}.";


    public const string SettingsRecovered =
        "Settings file was damaged. A copy was saved as settings.bad.json and defaults were restored.";

    public const string SettingsUnreadable = "Could not read settings. Using defaults.";

    // --- Settings window ---
    public const string SettingsTitle = "SnapPlan Settings";
    public const string CaptureHotkey = "Capture hotkey";
    public const string HotkeyBoxTip = "Click here, then press the new key combination";
    public const string HotkeyPrompt = "Press the new key combination (Esc to keep the current one).";
    public const string HotkeyNotAllowed = "Use Ctrl, Alt, Shift or Win with a letter, digit or F-key (PrintScreen and F13–F24 also work alone).";
    public static string HotkeySaved(string hotkey) => $"Saved. Capture with {hotkey}.";
    public const string General = "General";
    public const string Appearance = "Theme";

    public static string ThemeName(SnapPlan.Core.Settings.AppTheme theme) => theme switch
    {
        SnapPlan.Core.Settings.AppTheme.Light => "Light",
        SnapPlan.Core.Settings.AppTheme.Dark => "Dark",
        _ => "Same as Windows",
    };
    public const string ResetStyles = "Reset remembered styles";
    public const string ResetStylesHint = "Styles of every kind of mark (colour, line, fonts, halo, fill, arrowheads), arrow bend, fade, sketch and canvas background go back to their defaults.";
    public const string ResetDone = "Done.";
    public const string Files = "Files";
    public const string OpenLogFolder = "Open log folder";
    public const string OpenSettingsFile = "Open settings folder (settings.json, for advanced edits)";

    // --- Editor ---
    public static string EditorTitle(int width, int height) => $"SnapPlan — {width} × {height}";

    public const string Cancel = "Cancel";
    public const string CloseWithoutCopying = "Close without copying";
    public const string CloseWithMarksQuestion = "Close this screenshot? Your marks will be lost.";

    public static string ExitWithEditorsQuestion(int count) =>
        count == 1 ? "One editor has unsaved marks. Exit anyway?" : $"{count} editors have unsaved marks. Exit anyway?";

    public const string ExitAnyway = "Exit";

    public const string ToolSelect = "Select (V)";
    public const string ToolArrow = "Arrow (A)";
    public const string ToolLeader = "Leader (L)";
    public const string ToolDimension = "Dimension (D)";
    public const string ToolHighlighter = "Highlighter (M)";
    public const string ToolFill = "Outline (F)";
    public const string ToolText = "Text (T)";
    public const string ToolRectangle = "Rectangle (R)";
    public const string ToolEllipse = "Ellipse (E)";
    public const string ToggleSketch = "Sketch — hand-drawn look for all marks";
    public const string ToggleFade = "Fade the screenshot (B)";
    public const string ComingSoon = " — coming soon";
    public const string Undo = "Undo (Ctrl+Z)";
    public const string Copy = "Copy";
    public const string CopyTip = "Copy to clipboard and close (Ctrl+C copies and keeps the editor open)";
    public const string SaveAs = "Save as…";
    public const string SaveAsTip = "Save as a PNG file (Ctrl+S)";
    public const string SaveFilter = "PNG image (*.png)|*.png";
    public static string SaveFileName(DateTime time) => $"SnapPlan {time:yyyy-MM-dd HH-mm-ss}.png";
    public static string SaveFailed(string reason) => $"Could not save the image: {reason}";
    public const string ZoomReset = "Zoom: Ctrl+wheel. Click for actual size (Ctrl+0)";
    public const string Canvas = "Canvas";
    public const string HaloToggle = "Halo — outline under the mark (H)";
    public const string HaloWhite = "White halo";
    public const string HaloBlack = "Black halo";
    public const string FadeOptions = "Fade amount and grayscale";
    public const string Rotate = "Rotate the picture";
    public const string RotateLeft = "Rotate 90° left";
    public const string RotateRight = "Rotate 90° right";
    public const string RotateReset = "Reset rotation";
    public const string RotationAngle = "Angle";
    public const string RotateStepLeft = "1° left";
    public const string RotateStepRight = "1° right";
    public const string CropEdges = "Crop edges";
    public const string ShowNorth = "Show north";
    public const string FadeAmount = "Fade amount";
    public const string Grayscale = "Grayscale";
    public const string LineType = "Line type";

    public static string LineName(SnapPlan.Core.Model.LinePattern line) => line switch
    {
        SnapPlan.Core.Model.LinePattern.Dashed => "Dashed",
        SnapPlan.Core.Model.LinePattern.Dotted => "Dotted",
        SnapPlan.Core.Model.LinePattern.DashArrows => "Dashes with arrows",
        SnapPlan.Core.Model.LinePattern.Chevrons => "Chevrons",
        SnapPlan.Core.Model.LinePattern.Cloud => "Cloud edge",
        _ => "Solid",
    };
    public const string CustomColor = "Custom colour";
    public const string MoreColors = "More colours…";
    public const string Colour = "Colour";
    public const string HeadFilled = "Filled arrowhead";
    public const string HeadOpen = "Open arrowhead";
    public const string HeadNone = "No arrowhead";
    public const string BothEnds = "Arrowheads at both ends";
    public const string LeaderDot = "Dot at the anchor";
    public const string LeaderArrow = "Arrow at the anchor";
    public const string DimensionTick = "Ticks at the ends";
    public const string DimensionArrow = "Arrows at the ends";
    public const string DimensionOpenArrow = "Open arrows at the ends";
    public const string DimensionDot = "Dots at the ends";
    public const string FillSolid = "Semi-transparent fill";
    public const string FillHatch = "ANSI31 hatch";
    public const string FillOpacity = "Fill opacity";
    public const string Font = "Font";
    public const string FontSize = "Font size";
    public const string Plate = "White plate under the text";
    public const string AlignLeft = "Align left";
    public const string AlignCenter = "Align centre";
    public const string AlignRight = "Align right";
    public const string Delete = "Delete (Del)";

    public static string LineWidth(double dip) => $"{dip:0.#} px line";

    public static string Background(SnapPlan.Core.Model.CanvasBackground bg) => bg switch
    {
        SnapPlan.Core.Model.CanvasBackground.White => "White",
        SnapPlan.Core.Model.CanvasBackground.DotGrid => "White with dot grid",
        SnapPlan.Core.Model.CanvasBackground.LineGrid => "White with line grid",
        SnapPlan.Core.Model.CanvasBackground.LightGray => "Light gray",
        SnapPlan.Core.Model.CanvasBackground.Dark => "Dark with grid",
        _ => bg.ToString(),
    };
}
