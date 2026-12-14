using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace Markshot;
public sealed class App : System.Windows.Application
{
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    private HwndSource? source; private Forms.NotifyIcon? tray; private System.Drawing.Icon? trayIcon; private Stream? trayIconStream; private Editor? editor; private char letter = 'S'; private int hotkeyId = 1; private bool registered, capturing; private readonly ICapture capture = new DesktopCapture();
    private string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings.json");
    [STAThread]
    public static int Main(string[] args)
    {
        System.Windows.Media.RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        if (args.Length != 0)
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            return Commands.Run(args, Console.Out, Console.Error);
        }
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += (_, _) => app.Initialize();
        return app.Run();
    }
    private void Initialize()
    {
        try { if (File.Exists(SettingsPath)) { var saved = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(SettingsPath)); if (saved?.Hotkey is { Length: 1 } key && key[0] >= 'A' && key[0] <= 'Z') letter = key[0]; } } catch (Exception ex) { MessageBox.Show($"Could not read settings; using Ctrl+Alt+S.\n{ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Warning); }
        source = new HwndSource(new HwndSourceParameters("Markshot hotkey") { Width = 0, Height = 0, WindowStyle = 0 }); source.AddHook(Hook);
        registered = RegisterHotKey(source.Handle, hotkeyId, 0x0001 | 0x0002 | 0x4000, letter);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("New capture", null, (_, _) => NewCapture());
        menu.Items.Add("Open editor", null, (_, _) => OpenEditor());
        menu.Items.Add("Open review…", null, (_, _) => ImportFile(review: true));
        menu.Items.Add("Try sample review", null, (_, _) => OpenExample());
        menu.Items.Add("Import image file", null, (_, _) => ImportFile());
        menu.Items.Add("Import clipboard image", null, (_, _) => ImportClipboard());
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());
        trayIconStream = Branding.OpenIcon(); trayIcon = new System.Drawing.Icon(trayIconStream);
        tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "Markshot", ContextMenuStrip = menu, Visible = true }; tray.DoubleClick += (_, _) => OpenEditor();
        if (!registered) MessageBox.Show($"Ctrl+Alt+{letter} is unavailable. Choose another hotkey in Settings. You can still start a capture from the tray.", "Markshot", MessageBoxButton.OK, MessageBoxImage.Warning);
        else tray.ShowBalloonTip(3000, "Markshot", $"Ready. Press Ctrl+Alt+{letter} or use the tray menu.", Forms.ToolTipIcon.Info);
    }
    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) { if (msg == 0x0312 && wParam.ToInt32() == hotkeyId) { handled = true; Dispatcher.BeginInvoke(new Action(NewCapture)); } return IntPtr.Zero; }
    private bool CanReplace(bool capture)
    {
        if (editor == null) return true;
        var dialog = new Window { Owner = editor, Icon = Branding.WindowIcon, Title = capture ? "Start new capture?" : "Import image?", Width = 430, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var panel = new StackPanel { Margin = new Thickness(16) }; dialog.Content = panel;
        panel.Children.Add(new TextBlock { Text = capture ? "Starting a new capture will replace the current unsaved session if you complete the capture." : "Importing an image will replace the current unsaved session if the import succeeds.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
        var buttons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right }; panel.Children.Add(buttons);
        var keep = new System.Windows.Controls.Button { Content = "Keep editing", IsDefault = true, IsCancel = true, MinWidth = 100, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 8, 0) };
        var replace = new System.Windows.Controls.Button { Content = capture ? "Start new capture" : "Import image", MinWidth = 120, Padding = new Thickness(8, 4, 8, 4) };
        keep.Click += (_, _) => dialog.DialogResult = false; replace.Click += (_, _) => dialog.DialogResult = true; buttons.Children.Add(keep); buttons.Children.Add(replace); return dialog.ShowDialog() == true;
    }
    private void ShowImage(BitmapSource image) => ShowSession(new Session(image));
    private void ShowSession(Session session)
    {
        var current = new Editor(session);
        current.Closed += (_, _) => { if (editor == current) editor = null; };
        // Construction and layout can fail. Keep the previous work until the new editor opens.
        current.Show();
        var previous = editor;
        editor = current;
        previous?.Close();
        current.Activate();
    }
    private void NewCapture()
    {
        if (capturing) return; capturing = true; bool hidden = false;
        try { if (!CanReplace(true)) return; hidden = editor != null && editor.IsVisible; if (hidden) editor!.Hide(); var image = capture.SelectRegion(); if (image != null) ShowImage(image); else if (hidden) editor!.Show(); }
        catch (Exception ex) { if (hidden && editor != null) editor.Show(); MessageBox.Show($"Capture failed: {ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { capturing = false; }
    }
    private void OpenEditor() { if (editor != null) { editor.Show(); editor.Activate(); } else MessageBox.Show("No active session. Start a capture or import an image from the tray menu.", "Markshot"); }
    private void OpenExample()
    {
        if (!CanReplace(false)) return;
        try { ShowSession(Review.Example()); }
        catch (Exception ex) { MessageBox.Show($"Sample could not open: {ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private void ImportFile(bool review = false)
    {
        if (!CanReplace(false)) return;
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = review ? "Open a Markshot review — choose manifest.json" : "Import image",
            Filter = review ? "Markshot review|manifest.json" : "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files|*.*"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            if (review) ShowSession(Review.Open(dialog.FileName));
            else
            {
                using var stream = File.OpenRead(dialog.FileName);
                ShowImage(Review.LoadImage(stream));
            }
        }
        catch (Exception ex) { MessageBox.Show($"Import failed: {ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private void ImportClipboard()
    {
        if (!CanReplace(false)) return; try { if (!System.Windows.Clipboard.ContainsImage()) { MessageBox.Show("The clipboard does not contain an image.", "Markshot"); return; } var image = System.Windows.Clipboard.GetImage(); if (image == null) throw new InvalidOperationException("Clipboard image could not be read."); ShowImage(image); } catch (Exception ex) { MessageBox.Show($"Clipboard import failed: {ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private sealed class SettingsData { public string Hotkey { get; set; } = "S"; }
    private void ShowSettings()
    {
        var window = new Window { Icon = Branding.WindowIcon, Title = "Markshot settings", Width = 360, Height = 180, WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize }; var panel = new StackPanel { Margin = new Thickness(16) }; window.Content = panel;
        panel.Children.Add(new TextBlock { Text = "Capture hotkey: Ctrl + Alt + letter" }); var choices = new ComboBox { Margin = new Thickness(0, 6, 0, 8), ItemsSource = Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).ToList(), SelectedItem = letter.ToString() }; panel.Children.Add(choices);
        var save = new System.Windows.Controls.Button { Content = "Save settings", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 4, 10, 4) }; panel.Children.Add(save);
        save.Click += (_, _) =>
        {
            char next = ((string)choices.SelectedItem)[0]; int nextId = hotkeyId == 1 ? 2 : 1; bool replace = next != letter || !registered;
            if (replace && !RegisterHotKey(source!.Handle, nextId, 0x0001 | 0x0002 | 0x4000, next)) { MessageBox.Show(window, $"Ctrl+Alt+{next} is already in use or unavailable. Your current hotkey is unchanged.", "Markshot", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!); File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new SettingsData { Hotkey = next.ToString() })); }
            catch (Exception ex) { if (replace) UnregisterHotKey(source!.Handle, nextId); MessageBox.Show(window, $"Could not save settings: {ex.Message}", "Markshot", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            if (replace) { if (registered) UnregisterHotKey(source!.Handle, hotkeyId); hotkeyId = nextId; letter = next; registered = true; } window.Close();
        }; window.ShowDialog();
    }
    private void ExitApp() { if (editor != null && MessageBox.Show(editor, "Exit and discard the current unsaved session?", "Markshot", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return; editor?.Close(); Shutdown(); }
    protected override void OnExit(ExitEventArgs e)
    {
        if (source != null) { if (registered) UnregisterHotKey(source.Handle, hotkeyId); source.Dispose(); }
        if (tray != null) { tray.Visible = false; var menu = tray.ContextMenuStrip; tray.Dispose(); menu?.Dispose(); }
        trayIcon?.Dispose(); trayIconStream?.Dispose();
        base.OnExit(e);
    }
}
