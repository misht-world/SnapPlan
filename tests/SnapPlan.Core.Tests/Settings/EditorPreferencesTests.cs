using SnapPlan.Core.Geometry;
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
        var arrow = p.StyleFor(ShapeKind.Arrow, 1);
        Assert.True(arrow.Halo);
        Assert.Equal(ShapeStyle.HaloWhite, arrow.HaloColor);
        Assert.Equal(ShapeStyle.DefaultColor, arrow.Color);
        Assert.Equal(0.4, p.FadeIntensity);
        Assert.False(p.InitialFade.Enabled);
        Assert.Equal(EditorPreferences.StraightBend, p.ArrowBend);
    }

    [Fact]
    public void Each_kind_keeps_its_own_style()
    {
        var black = ShapeStyle.Default(1) with { Color = Color32.FromHex("#111111") };
        var greenDashed = ShapeStyle.Default(1) with { Color = Color32.FromHex("#16A34A"), Line = LinePattern.Dashed };
        var p = EditorPreferences.Default
            .WithStyle(ShapeKind.Leader, black, 1)
            .WithStyle(ShapeKind.Cloud, greenDashed, 1);

        Assert.Equal(black, p.StyleFor(ShapeKind.Leader, 1));
        Assert.Equal(greenDashed, p.StyleFor(ShapeKind.Cloud, 1));
        Assert.Equal(ShapeStyle.Default(1), p.StyleFor(ShapeKind.Arrow, 1)); // untouched kinds keep the default
    }

    [Fact]
    public void Round_trips_through_settings()
    {
        var p = EditorPreferences.Default
            .WithStyle(ShapeKind.Text, ShapeStyle.Default(1.5) with { Color = Color32.FromHex("#2563EB"), FontFamily = "Arial", Plate = false }, 1.5)
            .WithStyle(ShapeKind.Contour, ShapeStyle.Default(1) with { Fill = FillKind.Hatch, Halo = false, HaloColor = ShapeStyle.HaloBlack }, 1)
            .WithStyle(ShapeKind.Dimension, ShapeStyle.Default(1) with { DimensionEnd = DimensionEnd.Dot }, 1)
            with { Background = CanvasBackground.Dark, FadeIntensity = 0.65, FadeGrayscale = true, Sketch = true, ArrowBend = new PointD(0.5, 0.25), SaveFolder = @"D:\Drawings" };

        Assert.Equal(p, new AppSettings().WithPreferences(p).ToPreferences());
    }

    [Fact]
    public void Invalid_values_fall_back_to_defaults()
    {
        var s = new AppSettings
        {
            FadeIntensity = 5,
            CanvasBackground = "Plaid",
            Styles = new()
            {
                ["Arrow"] = new StyleSettings { Color = "not a colour", Width = 7, HaloColor = "#12", ArrowHead = "Spear" },
                ["NoSuchKind"] = new StyleSettings(),
            },
        };
        var p = s.ToPreferences();
        var arrow = p.StyleDipFor(ShapeKind.Arrow);
        Assert.Equal(ShapeStyle.DefaultColor, arrow.Color);
        Assert.Equal(2, arrow.WidthDip);
        Assert.Equal(ShapeStyle.HaloWhite, arrow.HaloColor);
        Assert.Equal(ArrowHead.Filled, arrow.Head);
        Assert.Equal(FadeSettings.MaxIntensity, p.FadeIntensity);
        Assert.Equal(CanvasBackground.White, p.Background);
        Assert.Single(p.Styles);
    }

    [Fact]
    public void Style_is_stored_in_dip_and_applied_in_pixels()
    {
        var style = new ShapeStyle(Color32.FromHex("#16A34A"), 4.5, LinePattern.Dashed, Halo: false, ShapeStyle.HaloBlack, FontSize: 21);
        var p = EditorPreferences.Default.WithStyle(ShapeKind.Rectangle, style, dpiScale: 1.5);
        Assert.Equal(3, p.StyleDipFor(ShapeKind.Rectangle).WidthDip);
        Assert.Equal(new ShapeStyle(Color32.FromHex("#16A34A"), 3, LinePattern.Dashed, Halo: false, ShapeStyle.HaloBlack), p.StyleFor(ShapeKind.Rectangle, 1.0));
    }

    [Fact]
    public void Kind_of_every_shape()
    {
        var s = ShapeStyle.Default(1);
        Assert.Equal(ShapeKind.Arrow, ShapeKinds.Of(ArrowShape.FromDrag(s, new(0, 0), new(10, 0), false)));
        Assert.Equal(ShapeKind.Contour, ShapeKinds.Of(PolygonShape.Rectangle(s, new(0, 0), new(10, 10))));
        Assert.Equal(ShapeKind.Cloud, ShapeKinds.Of(CloudShape.Rectangle(s, new(0, 0), new(10, 10), 20)));
        Assert.Equal(ShapeKind.Ellipse, ShapeKinds.Of(EllipseShape.FromDrag(s, new(0, 0), new(10, 10), false)));
    }
}

public class ArrowBendTests
{
    [Fact]
    public void Bend_is_repeated_on_a_new_arrow_of_another_size()
    {
        var first = (ArrowShape)ArrowShape.FromDrag(ShapeStyle.Default(1), new(0, 0), new(100, 0), false)
            .MoveHandle(1, new PointD(50, 20), false);
        Assert.Equal(new PointD(0.5, 0.2), first.Bend);

        var second = ArrowShape.FromDrag(ShapeStyle.Default(1), new(0, 0), new(0, 200), false, first.Bend);
        Assert.Equal(0, second.Mid.Y - 100, 9);
        Assert.Equal(-40, second.Mid.X, 9); // 0.2 × 200 to the left of a downward chord: same side as before
        Assert.Equal(first.Bend.Y, second.Bend.Y, 9);
    }

    [Fact]
    public void No_bend_means_straight()
    {
        Assert.True(ArrowShape.FromDrag(ShapeStyle.Default(1), new(0, 0), new(100, 50), false).IsStraight);
        Assert.True(ArrowShape.FromDrag(ShapeStyle.Default(1), new(0, 0), new(100, 50), false, EditorPreferences.StraightBend).IsStraight);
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

    [Fact]
    public void Per_kind_styles_survive_the_file()
    {
        var path = Path.Combine(Path.GetTempPath(), "SnapPlanTests", Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var p = EditorPreferences.Default.WithStyle(ShapeKind.Leader, ShapeStyle.Default(1) with { Color = Color32.FromHex("#111111") }, 1);
            var store = new SettingsStore(path);
            store.Save(new AppSettings().WithPreferences(p));
            Assert.Equal(p, store.Load().Settings.ToPreferences());
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}
