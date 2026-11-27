using System.Diagnostics;
using SnapPlan.App.Capture;
using SnapPlan.App.Export;
using SnapPlan.App.Infrastructure;
using SnapPlan.Core.Settings;

namespace SnapPlan.App.Editor;

/// <summary>Opens editor windows for captures (several may be open) and closes them on exit.</summary>
/// <param name="preferences">Current remembered editor choices (style, halo, fade, background).</param>
/// <param name="remember">Called when an editor changes one of them.</param>
internal sealed class EditorManager(Func<EditorPreferences> preferences, Action<EditorPreferences> remember, Action<string> warn)
{
    private readonly List<EditorWindow> _open = [];

    public void Open(CapturedArea area)
    {
        var started = Stopwatch.GetTimestamp();
        var window = new EditorWindow(area, preferences(), remember, Copy);
        window.Closed += (_, _) =>
        {
            _open.Remove(window);
            // The screenshot is the bulk of an editor's memory: return it now.
            GC.Collect();
        };
        _open.Add(window);
        window.Show();
        Log.Info($"Editor opened in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
    }

    /// <summary>Asks once when any editor has marks. True when it is fine to exit.</summary>
    public bool ConfirmExit()
    {
        int withMarks = _open.Count(w => w.HasMarks);
        return withMarks == 0 || ConfirmDialog.Ask(null, Strings.ExitWithEditorsQuestion(withMarks), Strings.ExitAnyway);
    }

    public void CloseAll()
    {
        foreach (var window in _open.ToList())
            window.CloseWithoutAsking();
    }

    private void Copy(ExportedImage image, IntPtr owner)
    {
        if (ClipboardWriter.TrySetImage(owner, image))
            Log.Info($"Copied {image.Width}x{image.Height}");
        else
            warn(Strings.CopyFailed);
    }
}
