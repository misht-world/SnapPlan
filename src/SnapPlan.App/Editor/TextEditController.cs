using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor;

/// <summary>
/// In-place text input for text labels, leaders and dimensions (SPEC §3.2, §3.5, §3.7). A borderless TextBox sits exactly over
/// the text block, scaled with the view; the canvas draws the plate and leader line underneath, live.
/// Enter = new line; Ctrl+Enter, Esc or a click elsewhere = finish. An empty text is not created (or is
/// deleted when editing).
/// </summary>
internal sealed class TextEditController : ITextEditing
{
    private readonly EditorSession _session;
    private readonly ViewTransform _view;
    private readonly Canvas _overlay;
    private TextBox? _box;
    private Shape? _target;      // TextShape, LeaderShape or DimensionShape being edited, with the live text
    private bool _isNew;
    private PointD _leaderAt;    // where a new leader's drag ended (its text is laid out around it)
    private bool _closing;

    public TextEditController(EditorSession session, ViewTransform view, Canvas overlay)
    {
        _session = session;
        _view = view;
        _overlay = overlay;
        _view.Changed += Reposition;
    }

    public bool IsActive => _box is not null;

    /// <summary>The shape being edited (for the style panel).</summary>
    public Shape? Target => _target;

    /// <summary>Raised when editing ends (committed or cancelled).</summary>
    public event Action? Ended;

    public void BeginText(PointD position)
    {
        var shape = TextShape.Create(_session.StyleFor(ShapeKind.Text), position, "", _session.Measurer);
        Start(shape, isNew: true);
    }

    public void BeginLeader(PointD anchor, PointD at)
    {
        _leaderAt = at;
        var style = _session.StyleFor(ShapeKind.Leader);
        var size = TextFrame.Measure("", style, _session.Measurer);
        var leader = new LeaderShape(Guid.NewGuid(), style, anchor, LeaderShape.PlaceText(anchor, at, size, style), "", size);
        Start(leader, isNew: true);
    }

    public void BeginDimension(DimensionShape dimension) =>
        Start(dimension with { Id = Guid.NewGuid(), Style = _session.StyleFor(ShapeKind.Dimension), Text = "" }, isNew: true);

    public void Edit(Shape shape)
    {
        if (shape is not (TextShape or LeaderShape or DimensionShape))
            return;
        _session.Hidden.Add(shape.Id);
        Start(shape, isNew: false);
    }

    /// <summary>Applies a style change from the style panel to the text being typed.</summary>
    public void ApplyStyle(Func<ShapeStyle, ShapeStyle> change)
    {
        if (_target is null || _box is null)
            return;
        Update(_target.WithStyle(change(_target.Style)));
        ApplyFont();
    }

    public void Commit()
    {
        if (_box is null || _target is null || _closing)
            return;
        _closing = true;
        string text = _box.Text.Replace("\r\n", "\n").TrimEnd('\n', ' ');
        var final = _session.Relayout(WithText(_target, text));
        bool wasNew = _isNew;
        var original = wasNew ? null : _session.Scene.Find(_target.Id);
        Close();

        if (text.Length == 0)
        {
            if (original is not null)
                _session.Execute(new RemoveShapesCommand([original.Id]));
            return;
        }
        if (wasNew)
        {
            _session.Execute(new AddShapesCommand([final]));
            _session.Created(final.Id);
        }
        else if (original is not null)
        {
            if (original != final)
                _session.Execute(new ReplaceShapesCommand([original], [final]));
            _session.Select([final.Id]);
        }
    }

    public void Cancel()
    {
        if (_box is null)
            return;
        _closing = true;
        Close();
    }

    private void Start(Shape shape, bool isNew)
    {
        if (IsActive)
            Commit();
        _closing = false;
        _isNew = isNew;
        _session.ClearSelection();

        _box = new TextBox
        {
            Text = TextOf(shape),
            AcceptsReturn = true,
            AcceptsTab = false,
            TextWrapping = TextWrapping.NoWrap,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            MinWidth = 4,
            Template = BareTemplate(),
            OverridesDefaultStyle = true,
        };
        _box.TextChanged += (_, _) => { if (_target is not null) Update(WithText(_target, _box.Text.Replace("\r\n", "\n"))); };
        _box.PreviewKeyDown += OnKey;
        _box.LostKeyboardFocus += (_, _) => Commit();
        _overlay.Children.Add(_box);

        Update(shape);
        ApplyFont();
        _box.CaretIndex = _box.Text.Length;
        _box.Dispatcher.BeginInvoke(() =>
        {
            _box?.Focus();
            if (_box is not null)
                Keyboard.Focus(_box);
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (e.Key == Key.Escape || (e.Key == Key.Enter && ctrl))
        {
            e.Handled = true;
            Commit();
        }
    }

    /// <summary>New live state: re-measured, the leader's text re-placed around its drag end, drawn without text.</summary>
    private void Update(Shape shape)
    {
        var measured = _session.Relayout(shape);
        if (_isNew && measured is LeaderShape leader)
            measured = leader with { Position = LeaderShape.PlaceText(leader.Anchor, _leaderAt, leader.Size, leader.Style) };
        _target = measured;
        // The canvas draws the plate (and leader line) live, sized to the typed text; the TextBox shows the letters.
        _session.Draft = WithText(measured, "");
        _session.Invalidate();
        Reposition();
    }

    private void ApplyFont()
    {
        if (_box is null || _target is null)
            return;
        _box.FontFamily = new FontFamily(_target.Style.FontFamily);
        _box.TextAlignment = _target is TextShape { Style.Align: var align }
            ? align switch { TextAlign.Center => TextAlignment.Center, TextAlign.Right => TextAlignment.Right, _ => TextAlignment.Left }
            : TextAlignment.Left;
        _box.Foreground = new SolidColorBrush(WpfRenderer.ToColor(_target.Style.Color));
        _box.CaretBrush = _box.Foreground;
        Reposition();
    }

    private void Reposition()
    {
        if (_box is null || _target is null)
            return;
        var position = _target switch
        {
            TextShape t => t.TextOrigin,
            LeaderShape l => l.Position,
            DimensionShape d => d.TextPosition,
            _ => default,
        };
        var at = _view.ToView(position);
        Canvas.SetLeft(_box, at.X);
        Canvas.SetTop(_box, at.Y);
        _box.FontSize = Math.Max(1, _target.Style.FontSize * _view.Scale);
    }

    private void Close()
    {
        if (_box is not null)
        {
            _overlay.Children.Remove(_box);
            _box = null;
        }
        _target = null;
        _session.Draft = null;
        _session.Hidden.Clear();
        _session.Invalidate();
        Ended?.Invoke();
    }

    private static string TextOf(Shape shape) => shape switch
    {
        TextShape t => t.Text,
        LeaderShape l => l.Text,
        DimensionShape d => d.Text,
        _ => "",
    };

    private static Shape WithText(Shape shape, string text) => shape switch
    {
        TextShape t => t with { Text = text },
        LeaderShape l => l with { Text = text },
        DimensionShape d => d with { Text = text },
        _ => shape,
    };

    /// <summary>A TextBox template without chrome or padding, so the caret sits where the text is drawn.</summary>
    private static ControlTemplate BareTemplate()
    {
        var template = new ControlTemplate(typeof(TextBox));
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        host.SetValue(Control.PaddingProperty, new Thickness(0));
        template.VisualTree = host;
        return template;
    }
}
