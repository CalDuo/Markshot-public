using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Markshot;

namespace Markshot.Checks;

internal static partial class Program
{
    private static void DragGuard()
    {
        foreach (Key key in new[] { Key.Enter, Key.S, Key.Z, Key.Y })
            Check(ShortcutPolicy.Resolve(key, ModifierKeys.Control, false, dragging: true) == ShortcutCommand.Busy,
                $"Ctrl+{key} interrupted an unfinished drag");
        Check(ShortcutPolicy.Resolve(Key.Delete, ModifierKeys.None, false, true) == ShortcutCommand.Busy, "Delete during drag");
        Check(ShortcutPolicy.Resolve(Key.Escape, ModifierKeys.None, false, true) == ShortcutCommand.Cancel, "Escape no longer cancels");
    }

    private static void EditorDecisions()
    {
        var state = Review.Example();
        var editor = new Editor(state);
        try
        {
            editor.Show();
            editor.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var list = VisualControls<ListBox>(editor).Single();
            var note = VisualControls<TextBox>(editor).Single();
            Check(list.SelectedIndex == 0 && note.Text == state.Marks[0].Note, "Review opens without a selected note");
            void Decide(string choice)
            {
                var button = VisualControls<ToggleButton>(editor).Single(b => b.Content as string == choice);
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Check(button.IsChecked == true, "No selected decision");
            }
            const string revised = "Name this button “Export week” and include the dates in the file name.";
            note.Text = revised;
            Decide("Accept");
            list.SelectedIndex = 1;
            Decide("Reject");
            list.SelectedIndex = 2;
            Check(note.Text == state.Marks[2].Note, "Changing decisions broke note selection");
            var saved = Review.Open(SaveReview(state));
            Check(saved.Marks[0].Decision == Decision.Accepted && saved.Marks[0].Note == revised &&
                saved.Marks[1].Decision == Decision.Rejected && saved.Marks[2].Decision == Decision.Pending,
                "Editor did not persist decisions and outgoing note");
            foreach (var size in new[] { (1100, 680), (720, 460) })
            {
                editor.Width = size.Item1;
                editor.Height = size.Item2;
                editor.UpdateLayout();
                var fit = VisualControls<Button>(editor).Single(b => (b.ToolTip as string) == "Fit screenshot to window");
                fit.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                editor.UpdateLayout();
                var content = (FrameworkElement)editor.Content;
                Check(note.ActualHeight >= 48 && fit.IsVisible, "Narrow layout hid the note or Fit control");
                var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(content);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(output, $"editor-{size.Item1}.png"), Renderer.Png(bitmap));
            }
        }
        finally { editor.Close(); }
    }

    private static IEnumerable<T> VisualControls<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var descendant in VisualControls<T>(child)) yield return descendant;
        }
    }
    private static void EditorRowSelection()
    {
        var session = new Session(Solid());
        session.Add(MarkShape.Rectangle, new Rect(10, 10, 30, 30), "first note");
        session.Add(MarkShape.Ellipse, new Rect(60, 10, 30, 30), "second note");
        var edited = session.AddFreehand([new(100, 20), new(140, 30)], "third note");
        var window = new Editor(session);
        try
        {
            window.Show(); window.Activate(); window.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var list = VisualControls<ListBox>(window).Single();
            var note = VisualControls<TextBox>(window).Single();
            list.SelectedIndex = 2; window.UpdateLayout();
            Check(note.Text == "third note" && note.Focus(), "Selected note did not receive keyboard focus");
            note.Text = "updated Ω\nsecond line";
            var firstRow = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
            // ListBoxItem focuses before selecting. Losing note focus must not destroy this mouse target.
            firstRow.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonDownEvent
            });
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(list.SelectedIndex == 0 && note.Text == "first note", "A single row click was lost while committing the previous note");
            Check(session.Marks.Single(m => m.Id == edited.Id).Note == "updated Ω\nsecond line", "Switching rows lost the outgoing note revision");
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(firstRow);
            Check(peer != null && peer.GetName().Contains("first note", StringComparison.Ordinal), "Accessible row name does not identify the annotation note");
        }
        finally { window.Close(); }
    }
}
