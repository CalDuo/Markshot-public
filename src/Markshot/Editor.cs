using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Markshot.Checks")]

namespace Markshot;
internal enum ShortcutCommand { Finish, SaveReview, Cancel, Select, New, Rectangle, Ellipse, Freehand, Redact, Crop, Delete, Undo, Redo, Busy }
internal static class ShortcutPolicy
{
    internal static ShortcutCommand? Resolve(Key key, ModifierKeys modifiers, bool textEntry, bool dragging = false)
    {
        if (dragging && key != Key.Escape) return ShortcutCommand.Busy;
        if (key == Key.Enter && modifiers == ModifierKeys.Control) return ShortcutCommand.Finish;
        if (key == Key.S && modifiers == ModifierKeys.Control) return ShortcutCommand.SaveReview;
        if (key == Key.Escape) return ShortcutCommand.Cancel;
        if (textEntry) return null;
        if (modifiers == ModifierKeys.Control) return key switch { Key.Z => ShortcutCommand.Undo, Key.Y => ShortcutCommand.Redo, _ => null };
        if (modifiers != ModifierKeys.None) return null;
        return key switch { Key.V => ShortcutCommand.Select, Key.N => ShortcutCommand.New, Key.R => ShortcutCommand.Rectangle, Key.E => ShortcutCommand.Ellipse, Key.F => ShortcutCommand.Freehand, Key.X => ShortcutCommand.Redact, Key.C => ShortcutCommand.Crop, Key.Delete => ShortcutCommand.Delete, _ => null };
    }
}
internal sealed class Editor : Window
{
    private readonly IAnnotationState session; private readonly IRenderer renderer = new WpfRenderer(); private readonly IClipboardService clipboard = new ClipboardService(); private readonly Canvas canvas = new() { Background = Brushes.Transparent, Focusable = true }; private readonly TextBox note = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MinHeight = 100 };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    private readonly ListBox list = new() { MinHeight = 64 };
    private MarkShape shape = MarkShape.Rectangle; private string tool = "select"; private Guid? selected; private Point start; private bool dragging; private string gesture = ""; private Mark? original; private double zoom = 1; private bool loading;
    private readonly Dictionary<string, ToggleButton> modes = new(); private bool syncingModes; private readonly TextBlock zoomLabel = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
    private Polyline? strokePreview;
    private readonly Dictionary<Decision, ToggleButton> decisions = new();
    private readonly TextBlock noteLabel = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBlock marksLabel = new() { FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
    private readonly ScrollViewer scroll = new();
    private sealed class Item : System.ComponentModel.INotifyPropertyChanged
    {
        public Guid Id { get; }
        private string label;
        public string Label { get => label; set { if (label == value) return; label = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Label))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public Item(Guid id, string label) { Id = id; this.label = label; }
        public override string ToString() => Label;
    }
    public Editor(BitmapSource image) : this(new Session(image)) { }
    internal Editor(IAnnotationState state)
    {
        session = state; base.Icon = Branding.WindowIcon; Title = "Markshot editor"; var work = SystemParameters.WorkArea; Width = Math.Min(1100, work.Width); Height = Math.Min(680, work.Height); MinWidth = Math.Min(700, work.Width); MinHeight = Math.Min(450, work.Height); WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Resources = new ResourceDictionary { Source = new Uri("/Markshot;component/EditorStyles.xaml", UriKind.Relative) };
        Style StyleFor(string name) => (Style)Resources[name];
        Foreground = (Brush)Resources["Ink"];
        FontSize = 13;
        UseLayoutRounding = true;
        var root = new DockPanel { Background = Brushes.White };
        Content = root;
        var bar = new DockPanel { Margin = new Thickness(4, 3, 6, 2) };
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        var pinned = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(pinned, Dock.Right);
        bar.Children.Add(pinned);
        ToolBar AddBar(DockPanel panel)
        {
            var tools = new ToolBar { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            var tray = new ToolBarTray { IsLocked = true, Background = Brushes.Transparent };
            tray.ToolBars.Add(tools);
            panel.Children.Add(tray);
            return tools;
        }
        var toolbar = AddBar(bar);
        var secondary = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(242, 246, 251)) };
        DockPanel.SetDock(secondary, Dock.Top);
        root.Children.Add(secondary);
        var actions = AddBar(secondary);
        FrameworkElement Icon(string data)
        {
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data), Width = 15, Height = 15, Stretch = Stretch.Uniform,
                StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(0, 0, 4, 0)
            };
            icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ButtonBase), 1)
            });
            return icon;
        }
        StackPanel ContentFor(string label, string icon) { var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(Icon(icon)); p.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }); return p; }
        void Button(string label, string tip, string icon, Action action, bool primary = false, Panel? target = null)
        {
            var b = new Button { Content = ContentFor(label, icon), ToolTip = tip, Style = StyleFor(primary ? "Primary" : "Action") };
            AutomationProperties.SetName(b, tip);
            b.Click += (_, _) => Run(action);
            if (target == null) actions.Items.Add(b); else target.Children.Add(b);
        }
        void Mode(string key, string label, string tip, string icon, Action action)
        {
            var b = new ToggleButton { Content = ContentFor(label, icon), ToolTip = tip, Style = StyleFor("Choice") };
            AutomationProperties.SetName(b, tip);
            b.Checked += (_, _) => { if (!syncingModes) Run(() => { action(); UpdateModes(); }); };
            b.Unchecked += (_, _) => { if (!syncingModes && activeMode == key) UpdateModes(); };
            modes[key] = b;
            toolbar.Items.Add(b);
        }
        Mode("select", "Select (V)", "Select and move (V)", "M 2,1 L 2,14 L 5,11 L 8,16 L 10,15 L 7,10 L 12,10 Z", () => SetTool("select"));
        Mode("new", "New (N)", "New mark using last shape (N)", "M 2,8 L 14,8 M 8,2 L 8,14", () => SetTool("draw", "new"));
        Mode("rectangle", "Rectangle (R)", "Rectangle mark (R)", "M 2,3 L 14,3 L 14,13 L 2,13 Z", () => { shape = MarkShape.Rectangle; SetTool("draw", "rectangle"); });
        Mode("ellipse", "Ellipse (E)", "Ellipse mark (E)", "M 2,8 A 6,5 0 1 0 14,8 A 6,5 0 1 0 2,8", () => { shape = MarkShape.Ellipse; SetTool("draw", "ellipse"); });
        Mode("freehand", "Free draw (F)", "Free draw (F)", "M 1,13 Q 4,2 7,9 Q 10,15 15,2", () => { shape = MarkShape.Freehand; SetTool("draw", "freehand"); });
        toolbar.Items.Add(new Separator());
        Button("Delete (Del)", "Delete selected mark (Delete)", "M 3,4 L 13,4 M 5,4 L 5,14 L 11,14 L 11,4 M 6,2 L 10,2", DeleteSelected);
        Button("Undo (Ctrl+Z)", "Undo (Ctrl+Z)", "M 6,3 L 2,7 L 6,11 M 2,7 L 10,7 Q 14,7 14,12", Undo);
        Button("Redo (Ctrl+Y)", "Redo (Ctrl+Y)", "M 10,3 L 14,7 L 10,11 M 14,7 L 6,7 Q 2,7 2,12", Redo);
        actions.Items.Add(new Separator());
        Mode("redact", "Redact (X)", "Redact pixels (X)", "M 2,3 L 14,3 L 14,13 L 2,13 Z M 3,12 L 13,4 M 3,8 L 8,4 M 8,12 L 13,8", () => Special("redact"));
        Mode("crop", "Crop (C)", "Crop image (C)", "M 4,1 L 4,12 L 15,12 M 1,4 L 12,4 L 12,15", () => Special("crop"));
        Button("Copy marked", "Copy marked image", "M 4,4 L 13,4 L 13,14 L 4,14 Z M 2,11 L 2,2 L 10,2", () => { Commit(); clipboard.CopyImage(renderer.Marked(session)); status.Text = "Marked image copied."; });
        Button("Copy notes", "Copy notes", "M 3,2 L 13,2 L 13,14 L 3,14 Z M 5,5 L 11,5 M 5,8 L 11,8 M 5,11 L 9,11", () => { Commit(); clipboard.CopyText(renderer.Notes(session)); status.Text = "Notes copied."; });
        Button("Save PNG", "Save marked PNG", "M 2,2 L 12,2 L 14,4 L 14,14 L 2,14 Z M 5,2 L 5,6 L 11,6 L 11,2 M 5,14 L 5,9 L 11,9 L 11,14", SavePng);
        Button("Save bundle", "Save bundle", "M 2,4 L 7,4 L 8,6 L 14,6 L 14,13 L 2,13 Z", SaveBundle);
        actions.Items.Add(new Separator());
        Button("Copy accepted", "Copy only accepted findings as JSON for a coding agent", "M 2,2 L 12,2 L 12,6 M 2,2 L 2,14 L 6,14 M 6,10 L 9,13 L 15,7", CopyAccepted);
        Button("", "Zoom out", "M 2,8 L 14,8", () => SetZoom(zoom / 1.25), target: pinned); pinned.Children.Add(zoomLabel); Button("", "Zoom in", "M 2,8 L 14,8 M 8,2 L 8,14", () => SetZoom(zoom * 1.25), target: pinned);
        Button("Fit", "Fit screenshot to window", "M 1,6 L 1,1 L 6,1 M 10,1 L 15,1 L 15,6 M 15,10 L 15,15 L 10,15 M 6,15 L 1,15 L 1,10", Fit, target: pinned);
        Button("Finish (Ctrl+Enter)", "Finish and copy review (Ctrl+Enter)", "M 2,8 L 6,12 L 14,3", Finish, true, pinned);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292), MinWidth = 250 });
        root.Children.Add(grid);
        scroll.HorizontalScrollBarVisibility = scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.Background = new SolidColorBrush(Color.FromRgb(52, 61, 74));
        canvas.HorizontalAlignment = HorizontalAlignment.Center;
        canvas.VerticalAlignment = VerticalAlignment.Center;
        scroll.Content = canvas;
        grid.Children.Add(scroll);
        var side = new DockPanel { Margin = new Thickness(14, 10, 14, 12) };
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);
        void AddToSide(FrameworkElement control, Dock dock)
        {
            DockPanel.SetDock(control, dock);
            side.Children.Add(control);
        }
        var save = new Button
        {
            Content = "Save review…   Ctrl+S", FontWeight = FontWeights.SemiBold, Padding = new Thickness(8, 6, 8, 6),
            Style = StyleFor("Action"), Foreground = (Brush)Resources["Accent"], BorderBrush = (Brush)Resources["Accent"],
            ToolTip = "Save an editable copy with current pixels and all decisions, including rejected notes."
        };
        AutomationProperties.SetName(save, "Save editable review");
        save.Click += (_, _) => Run(SaveReview);
        AddToSide(save, Dock.Bottom);
        status.MinHeight = 44;
        status.FontSize = 12;
        status.Foreground = new SolidColorBrush(Color.FromRgb(71, 92, 116));
        status.Margin = new Thickness(0, 8, 0, 4);
        AddToSide(status, Dock.Bottom);
        AddToSide(marksLabel, Dock.Top);
        list.Style = StyleFor("ReviewList");
        side.SizeChanged += (_, _) => list.Height = Math.Clamp(Math.Min(side.ActualHeight - 243, side.ActualHeight * 0.32), 64, 220);
        list.SizeChanged += (_, _) => { if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem); };
        list.Margin = new Thickness(0, 0, 0, 12);
        AddToSide(list, Dock.Top);
        AddToSide(noteLabel, Dock.Top);
        var choices = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 8) };
        foreach (var choice in Enum.GetValues<Decision>())
        {
            var button = new ToggleButton
            {
                Content = choice switch { Decision.Accepted => "Accept", Decision.Rejected => "Reject", _ => "Pending" },
                Style = StyleFor("Choice"),
                Padding = new Thickness(3, 5, 3, 5),
                ToolTip = choice == Decision.Rejected ? "Keep in the editable review only" : "Include in shared images and notes"
            };
            button.Click += (_, _) => Run(() => Decide(choice));
            choices.Children.Add(button);
            decisions.Add(choice, button);
        }
        AddToSide(choices, Dock.Top);
        note.Padding = new Thickness(7);
        note.BorderBrush = (Brush)Resources["Outline"];
        note.FontSize = 14;
        note.MinHeight = 48;
        side.Children.Add(note);
        note.ToolTip = "Note for the selected mark"; AutomationProperties.SetName(note, "Mark note"); AutomationProperties.SetName(list, "Marks");
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.SelectionChanged += (_, _) => { if (loading) return; var next = (list.SelectedItem as Item)?.Id; Commit(); selected = next; LoadNote(); Draw(); SelectionHint(); };
        note.LostFocus += (_, _) => Commit();
        canvas.MouseLeftButtonDown += Down; canvas.MouseMove += Move; canvas.MouseLeftButtonUp += Up; canvas.LostMouseCapture += (_, _) => { if (dragging) CancelGesture(); };
        PreviewKeyDown += OnKey; Closing += (_, _) => Commit();
        Loaded += (_, _) => { selected = session.Marks.FirstOrDefault()?.Id; Fit(); UpdateModes(); Refresh(); };
    }
    private void Fit() => SetZoom(Math.Min(1, Math.Min((scroll.ActualWidth - 24) / session.Image.PixelWidth, (scroll.ActualHeight - 24) / session.Image.PixelHeight)));
    private bool GestureInProgress()
    {
        if (dragging) status.Text = "Release the mouse to finish this change, or press Escape to cancel.";
        return dragging;
    }
    private void Run(Action action)
    {
        if (GestureInProgress()) return;
        try { action(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Markshot", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private void Commit() { if (loading || selected is null) return; var m = session.Marks.FirstOrDefault(x => x.Id == selected); if (m != null && m.Note != note.Text) { m = m with { Note = note.Text }; session.Update(m); var item = list.Items.Cast<Item>().FirstOrDefault(i => i.Id == m.Id); if (item != null) item.Label = ItemLabel(m); } }
    private void LoadNote()
    {
        loading = true;
        var m = session.Marks.FirstOrDefault(x => x.Id == selected);
        note.Text = m?.Note ?? "";
        note.IsEnabled = m != null;
        noteLabel.Text = m == null ? "Select a mark to edit its note" : $"Note {m.Badge}   ·   {m.Decision}";
        foreach (var pair in decisions)
        {
            pair.Value.IsEnabled = m != null;
            pair.Value.IsChecked = m?.Decision == pair.Key;
        }
        loading = false;
    }
    private void Decide(Decision choice)
    {
        Commit();
        var mark = session.Marks.FirstOrDefault(m => m.Id == selected);
        if (mark == null) return;
        session.Update(mark with { Decision = choice });
        Refresh();
    }
    private static string NotePreview(string text)
    {
        const int limit = 60;
        var result = new System.Text.StringBuilder(limit + 1); bool space = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsWhiteSpace(c)) { space = result.Length > 0; continue; }
            int count = char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
            if (result.Length + (space ? 1 : 0) + count > limit) { result.Append('…'); break; }
            if (space) result.Append(' ');
            result.Append(c); if (count == 2) result.Append(text[++i]); space = false;
        }
        return result.Length == 0 ? "No note" : result.ToString();
    }
    private static string ItemLabel(Mark m)
    {
        string decision = m.Decision switch { Decision.Accepted => "✓ ", Decision.Rejected => "× ", _ => "" };
        string shape = m.Shape switch { MarkShape.Rectangle => "▭", MarkShape.Ellipse => "○", _ => "〰" };
        return $"{m.Badge}. {decision}{shape}  {NotePreview(m.Note)}";
    }
    private void UpdateList() { bool wasLoading = loading; loading = true; list.ItemsSource = session.Marks.Select(m => new Item(m.Id, ItemLabel(m))).ToList(); list.SelectedItem = list.Items.Cast<Item>().FirstOrDefault(i => i.Id == selected); loading = wasLoading; }
    private void Refresh()
    {
        int accepted = session.Marks.Count(m => m.Decision == Decision.Accepted);
        marksLabel.Text = accepted == 0 ? $"Marks ({session.Marks.Count})" : $"Marks ({session.Marks.Count})   ·   {accepted} accepted";
        UpdateList();
        if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
        LoadNote();
        Draw();
        SelectionHint();
    }
    private void SelectionHint()
    {
        if (tool != "select") return;
        status.Text = session.Marks.Count == 0 ? "Choose Rectangle, Ellipse or Free draw and drag on the image to add a mark."
            : session.Marks.Any(m => m.Decision == Decision.Rejected) ? "Finish skips rejected marks and closes. Save first to keep your decisions."
            : "Finish copies and closes. Save first to keep editing later.";
    }
    private void SetZoom(double value) { zoom = Math.Clamp(value, 0.01, 4); canvas.LayoutTransform = new ScaleTransform(zoom, zoom); zoomLabel.Text = $"{zoom:P0}"; Draw(); }
    private string activeMode = "select";
    private void UpdateModes() { syncingModes = true; try { foreach (var pair in modes) pair.Value.IsChecked = pair.Key == activeMode; } finally { syncingModes = false; } }
    private void SetTool(string value, string? mode = null) { CancelGesture(); tool = value; activeMode = mode ?? value; UpdateModes(); canvas.Cursor = value == "select" ? Cursors.Arrow : Cursors.Cross; status.Text = value switch { "draw" => "Drag on the image to add a mark.", "redact" => "Drag the area to redact.", "crop" => "Drag the area to retain.", _ => "Select a mark to move or resize it." }; }
    private void CancelGesture() { if (!dragging) return; dragging = false; canvas.ReleaseMouseCapture(); original = null; strokePreview = null; Draw(); }
    private void Undo() { Commit(); session.Undo(); selected = null; Refresh(); }
    private void Redo() { Commit(); session.Redo(); selected = null; Refresh(); }
    private void Special(string value) { string message = value == "redact" ? "Drag a rectangle to permanently cover those pixels in black in this session. Undo can restore them until the session is closed. Continue?" : "Drag a rectangle to crop the image. Pixels outside the selection will be removed from the current image; undo can restore them. Continue?"; if (MessageBox.Show(this, message, value == "redact" ? "Redact" : "Crop", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes) SetTool(value); else UpdateModes(); }
    private void Draw(Rect? preview = null)
    {
        canvas.Width = session.Image.PixelWidth; canvas.Height = session.Image.PixelHeight; canvas.Children.Clear(); canvas.Children.Add(new System.Windows.Controls.Image { Source = session.Image, Width = canvas.Width, Height = canvas.Height, IsHitTestVisible = false });
        foreach (var m in session.Marks)
        {
            int firstChild = canvas.Children.Count;
            var r = original != null && m.Id == original.Id && preview.HasValue && (gesture == "move" || gesture == "resize") ? preview.Value : new Rect(m.X, m.Y, m.Width, m.Height);
            if (m.Shape == MarkShape.Freehand) { var path = new System.Windows.Shapes.Path { Data = m.Geometry!.Drawing(), Stroke = Brushes.Gold, StrokeThickness = 3 / zoom, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false, RenderTransform = new TranslateTransform(r.X - m.X, r.Y - m.Y) }; canvas.Children.Add(path); }
            else { System.Windows.Shapes.Shape element = m.Shape == MarkShape.Ellipse ? new Ellipse() : new Rectangle(); element.Width = r.Width; element.Height = r.Height; element.Stroke = m.Id == selected ? Brushes.OrangeRed : Brushes.Gold; element.StrokeThickness = 3 / zoom; element.Fill = new SolidColorBrush(Color.FromArgb(65, 255, 220, 0)); element.IsHitTestVisible = false; Canvas.SetLeft(element, r.X); Canvas.SetTop(element, r.Y); canvas.Children.Add(element); }
            var badge = new Border
            {
                Width = BadgeWidth(m), Height = 24 / zoom, CornerRadius = new CornerRadius(12 / zoom),
                Background = Brushes.Gold, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1 / zoom),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = m.Badge.ToString(), FontSize = 14 / zoom, FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            Canvas.SetLeft(badge, Math.Max(0, Math.Min(canvas.Width - badge.Width, r.X)));
            Canvas.SetTop(badge, Math.Max(0, Math.Min(canvas.Height - badge.Height, r.Y)));
            canvas.Children.Add(badge);
            if (m.Id == selected && m.Shape != MarkShape.Freehand) { var grip = new Rectangle { Width = 10 / zoom, Height = 10 / zoom, Fill = Brushes.OrangeRed, IsHitTestVisible = false }; Canvas.SetLeft(grip, r.Right - grip.Width / 2); Canvas.SetTop(grip, r.Bottom - grip.Height / 2); canvas.Children.Add(grip); }
            if (m.Decision == Decision.Rejected)
            {
                badge.Background = Brushes.LightGray;
                for (int i = firstChild; i < canvas.Children.Count; i++) canvas.Children[i].Opacity = 0.55;
            }
        }
        if (preview.HasValue && gesture == "draw")
        {
            Shape p = tool == "draw" && shape == MarkShape.Ellipse ? new Ellipse() : new Rectangle();
            p.Width = preview.Value.Width;
            p.Height = preview.Value.Height;
            p.Stroke = Brushes.Red;
            p.StrokeThickness = 2 / zoom;
            if (tool == "redact") p.Fill = Brushes.Black;
            p.IsHitTestVisible = false;
            Canvas.SetLeft(p, preview.Value.X);
            Canvas.SetTop(p, preview.Value.Y);
            canvas.Children.Add(p);
        }
    }
    private Rect Between(Point a, Point b) => session.Clamp(new Rect(a, b));
    private Rect GestureRect(Point p)
    {
        if (original == null || gesture == "draw") return Between(start, p);
        if (gesture == "resize") return Between(new Point(original.X, original.Y), p);
        double x = Math.Clamp(original.X + p.X - start.X, 0, Math.Max(0, session.Image.PixelWidth - original.Width)); double y = Math.Clamp(original.Y + p.Y - start.Y, 0, Math.Max(0, session.Image.PixelHeight - original.Height)); return new Rect(x, y, original.Width, original.Height);
    }
    private double BadgeWidth(Mark mark) => Math.Max(24, 10 + mark.Badge.ToString().Length * 9) / zoom;
    private bool Hit(Mark mark, Point point)
    {
        double width = BadgeWidth(mark), height = 24 / zoom;
        double x = Math.Max(0, Math.Min(canvas.Width - width, mark.X));
        double y = Math.Max(0, Math.Min(canvas.Height - height, mark.Y));
        if (new Rect(x, y, width, height).Contains(point)) return true;
        if (mark.Shape != MarkShape.Freehand) return new Rect(mark.X, mark.Y, mark.Width, mark.Height).Contains(point);
        return mark.Geometry!.HitTest(point, 7 / zoom);
    }
    private Point ClampPoint(Point p) => new(Math.Clamp(p.X, 0, session.Image.PixelWidth), Math.Clamp(p.Y, 0, session.Image.PixelHeight));
    private void AddStrokePoint(Point p) { p = ClampPoint(p); if (strokePreview != null && (strokePreview.Points.Count == 0 || strokePreview.Points[^1] != p)) strokePreview.Points.Add(p); }
    private void Down(object sender, MouseButtonEventArgs e)
    {
        canvas.Focus(); Commit(); start = e.GetPosition(canvas); original = null; gesture = "draw";
        if (tool == "select")
        {
            var current = session.Marks.FirstOrDefault(m => m.Id == selected);
            if (current != null && current.Shape != MarkShape.Freehand && Math.Abs(start.X - (current.X + current.Width)) <= 10 / zoom && Math.Abs(start.Y - (current.Y + current.Height)) <= 10 / zoom) { original = current; gesture = "resize"; }
            else { original = session.Marks.Reverse().FirstOrDefault(m => Hit(m, start)); if (original == null) { selected = null; Refresh(); return; } selected = original.Id; gesture = "move"; Refresh(); }
        }
        else if (tool == "draw" && shape == MarkShape.Freehand) { gesture = "freehand"; strokePreview = new Polyline { Stroke = Brushes.Gold, StrokeThickness = 3 / zoom, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false }; canvas.Children.Add(strokePreview); AddStrokePoint(start); }
        dragging = true; canvas.CaptureMouse(); e.Handled = true;
    }
    private void Move(object sender, System.Windows.Input.MouseEventArgs e) { var p = e.GetPosition(canvas); if (dragging) { if (gesture == "freehand") AddStrokePoint(p); else { var r = GestureRect(p); if (!r.IsEmpty) Draw(r); } canvas.Cursor = gesture == "resize" ? Cursors.SizeNWSE : gesture == "move" ? Cursors.SizeAll : Cursors.Cross; } else if (tool == "select") { var m = session.Marks.FirstOrDefault(x => x.Id == selected); canvas.Cursor = m != null && m.Shape != MarkShape.Freehand && Math.Abs(p.X - (m.X + m.Width)) <= 10 / zoom && Math.Abs(p.Y - (m.Y + m.Height)) <= 10 / zoom ? Cursors.SizeNWSE : session.Marks.Any(x => Hit(x, p)) ? Cursors.SizeAll : Cursors.Arrow; } }
    private void Up(object sender, MouseButtonEventArgs e)
    {
        if (!dragging) return; var end = e.GetPosition(canvas); if (gesture == "freehand") AddStrokePoint(end); dragging = false; canvas.ReleaseMouseCapture(); var r = GestureRect(end);
        Run(() =>
        {
            if (gesture == "freehand") { if (strokePreview == null || strokePreview.Points.Count < 2) { strokePreview = null; Draw(); return; } var mark = session.AddFreehand(strokePreview.Points); strokePreview = null; selected = mark.Id; SetTool("select"); Refresh(); note.Focus(); return; }
            if (original?.Shape != MarkShape.Freehand && (r.IsEmpty || r.Width < 1 || r.Height < 1)) { Draw(); return; }
            if (tool == "redact") { session.Redact(r); SetTool("select"); }
            else if (tool == "crop") { int lost = session.MarksLostByCrop(r); if (lost > 0 && MessageBox.Show(this, $"This crop removes {lost} mark(s) and their notes. Continue?", "Crop", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) { SetTool("select"); Draw(); return; } session.Crop(r); selected = null; SetTool("select"); }
            else if (original?.Shape == MarkShape.Freehand) session.MoveFreehand(original.Id, r.X - original.X, r.Y - original.Y);
            else if (original != null) session.Update(original with { X = r.X, Y = r.Y, Width = r.Width, Height = r.Height });
            else { var m = session.Add(shape, r); selected = m.Id; SetTool("select"); Refresh(); note.Focus(); return; }
            Refresh();
        });
    }
    private void DeleteSelected() { Commit(); if (selected.HasValue) session.Delete(selected.Value); selected = null; Refresh(); }
    private void OnKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var command = ShortcutPolicy.Resolve(e.Key, Keyboard.Modifiers, Keyboard.FocusedElement is System.Windows.Controls.TextBox, dragging);
        switch (command)
        {
            case ShortcutCommand.Busy: GestureInProgress(); break;
            case ShortcutCommand.Finish: Run(Finish); break;
            case ShortcutCommand.SaveReview: Run(SaveReview); break;
            case ShortcutCommand.Cancel:
            case ShortcutCommand.Select: SetTool("select"); break;
            case ShortcutCommand.New: SetTool("draw", "new"); break;
            case ShortcutCommand.Rectangle: shape = MarkShape.Rectangle; SetTool("draw", "rectangle"); break;
            case ShortcutCommand.Ellipse: shape = MarkShape.Ellipse; SetTool("draw", "ellipse"); break;
            case ShortcutCommand.Freehand: shape = MarkShape.Freehand; SetTool("draw", "freehand"); break;
            case ShortcutCommand.Redact: Special("redact"); break;
            case ShortcutCommand.Crop: Special("crop"); break;
            case ShortcutCommand.Delete: DeleteSelected(); break;
            case ShortcutCommand.Undo: Undo(); break;
            case ShortcutCommand.Redo: Redo(); break;
            default: return;
        }
        e.Handled = true;
    }
    private bool finishing;
    private void Finish()
    {
        if (finishing) return; finishing = true; try
        {
            Commit(); BitmapSource review;
            try { review = renderer.Review(session); }
            catch (ReviewTooLargeException ex)
            {
                var choice = MessageBox.Show(this, ex.Message + "\n\nYes: copy the full-resolution marked image (then paste it and use Copy notes).\nNo: copy the notes instead.\nCancel: return to the editor.", "Review too large", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (choice == MessageBoxResult.Yes) { clipboard.CopyImage(renderer.Marked(session)); status.Text = "Marked image copied. Paste it, then use Copy notes."; }
                else if (choice == MessageBoxResult.No) { clipboard.CopyText(renderer.Notes(session)); status.Text = "Notes copied. Use Copy marked for the image."; }
                return;
            }
            clipboard.CopyImage(review); status.Text = "Review copied to clipboard."; Close();
        }
        finally { finishing = false; }
    }
    private void SavePng() { Commit(); var dialog = new SaveFileDialog { Filter = "PNG image|*.png", FileName = "marked.png" }; if (dialog.ShowDialog(this) == true) System.IO.File.WriteAllBytes(dialog.FileName, renderer.Png(renderer.Marked(session))); }
    private void CopyAccepted()
    {
        Commit();
        int count = session.Marks.Count(m => m.Decision == Decision.Accepted);
        if (count == 0)
        {
            status.Text = "Accept a finding first. The clipboard hasn't changed.";
            return;
        }
        clipboard.CopyText(Review.AcceptedJson(session));
        status.Text = $"Copied {count} accepted finding(s) as JSON. Save to keep editing later.";
    }
    private void SaveReview()
    {
        Commit();
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Save a new editable review with the current base image and ALL notes, including rejected marks. Choose a parent folder.",
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        string folder = Bundle.Write(session, Bundle.NewFolder(dialog.SelectedPath), editable: true);
        string preview = System.IO.File.Exists(System.IO.Path.Combine(folder, "review.png"))
            ? "Share review.png for a flattened copy."
            : "Preview too large. Share marked.png and notes.md separately.";
        if (MessageBox.Show(this, $"Saved an editable review at\n{folder}\n\n{preview}\nThe full folder contains all decisions and rejected notes.\n\nCopy the folder path to your clipboard?",
            "Review saved", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            try { clipboard.CopyText(folder); }
            catch (Exception ex) { MessageBox.Show(this, $"Saved at\n{folder}\n\nCould not copy the path. {ex.Message}", "Review saved"); }
        }
    }
    private void SaveBundle() { Commit(); using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose a parent folder for the new Markshot bundle", UseDescriptionForTitle = true }; if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; string path = Bundle.Save(session, dialog.SelectedPath); try { clipboard.CopyText(path); MessageBox.Show(this, $"Bundle saved and path copied:\n{path}", "Markshot"); } catch (Exception ex) { MessageBox.Show(this, $"Bundle saved at:\n{path}\n\nCould not copy the path: {ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Warning); } }
}
