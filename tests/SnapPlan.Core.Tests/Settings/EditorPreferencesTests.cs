using SnapPlan.Core.Model;
using SnapPlan.Core.Settings;

namespace SnapPlan.Core.Tests.Settings;

public class EditorPreferencesTests
{
    [Fact]
    public void Defaults_match_spec()
    {
        var p = new AppSettings().ToPreferences();
        Assert.Equal(EditorPreferences.Default, p);
        Assert.True(p.Halo);
        Assert.Equal(ShapeStyle.HaloWhite, p.HaloColor);
        Assert.Equal(0.4, p.FadeIntensity);
        Assert.False(p.InitialFade.Enabled);
    }

    [Fact]
    public void Round_trips_through_settings()
    {
        var p = new EditorPreferences(CanvasBackground.Dark, Color32.FromHex("#2563EB"), 3, true,
            Halo: false, ShapeStyle.HaloBlack, 0.65, true);
        Assert.Equal(p, new AppSettings().WithPreferences(p).ToPreferences());
    }

    [Fact]
    public void Invalid_values_fall_back_to_defaults()
    {
        var s = new AppSettings { StyleColor = "not a colour", StyleWidth = 7, HaloColor = "#12", FadeIntensity = 5, CanvasBackground = "Plaid" };
        var p = s.ToPreferences();
        Assert.Equal(ShapeStyle.DefaultColor, p.Color);
        Assert.Equal(2, p.WidthDip);
        Assert.Equal(ShapeStyle.HaloWhite, p.HaloColor);
        Assert.Equal(FadeSettings.MaxIntensity, p.FadeIntensity);
        Assert.Equal(CanvasBackground.White, p.Background);
    }

    [Fact]
    public void Style_is_stored_in_dip_and_applied_in_pixels()
    {
        var p = EditorPreferences.Default.WithStyle(new ShapeStyle(Color32.FromHex("#16A34A"), 4.5, true, Halo: false, ShapeStyle.HaloBlack, FontSize: 21), dpiScale: 1.5);
        Assert.Equal(3, p.WidthDip);
        Assert.Equal(new ShapeStyle(Color32.FromHex("#16A34A"), 3, true, Halo: false, ShapeStyle.HaloBlack), p.StyleFor(1.0));
    }
}

public class AppSettingsJsonTests
{
    [Fact]
    public void Computed_values_are_not_written_to_the_file()
    {
        var path = Path.Combine(Path.GetTempPath(), "SnapPlanTests", Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            new SettingsStore(path).Save(new AppSettings());
            Assert.DoesNotContain("OrDefault", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}
