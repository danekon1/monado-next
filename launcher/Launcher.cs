// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Markup;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Monado Next")]
[assembly: System.Reflection.AssemblyProduct("Monado Next")]

namespace MonadoNext
{
    internal static class Program
    {
        internal static readonly string ReleaseVersion = typeof(Program).Assembly.GetName().Version.ToString(3);
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (folder != null && !File.Exists(System.IO.Path.Combine(folder.FullName, "tools", "Start-Baseline.ps1")))
                    folder = folder.Parent;
                if (folder == null) throw new InvalidOperationException("The Monado Next tools folder is missing.");
                string state = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Monado Next", "launcher.json");
                if (args.Contains("--prepare") || args.Contains("--play")) return ManagedLaunch(new Runtime(folder.FullName, ""), args);
                string home = LauncherUpdater.Home(folder.FullName);
                var runtime = new Runtime(folder.FullName, state, home);
                int installArg = Array.IndexOf(args, "--install");
                if (installArg >= 0 && installArg + 1 < args.Length) runtime.Options.Install = System.IO.Path.GetFullPath(args[installArg + 1]);
                if (args.Contains("--verify-ui")) return Verify(runtime);
                if (!args.Contains("--update-start") &&
                    LauncherUpdater.TryRedirect(home, new Version(ReleaseVersion), runtime.Options.Install)) return 0;
                var app = new Application();
                app.Run(new Launcher(runtime));
                return 0;
            }
            catch (Exception e)
            {
                if (args.Contains("--verify-ui") || args.Contains("--update-start")) Console.Error.WriteLine(e.Message);
                else MessageBox.Show(e.Message, "Monado Next", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private static int ManagedLaunch(Runtime runtime, string[] args)
        {
            try {
                string data = args.Where(a => a.StartsWith("--data=")).Select(a => a.Substring(7)).FirstOrDefault();
                if (string.IsNullOrWhiteSpace(data)) throw new ArgumentException("Pass --data=<game installation folder>.");
                runtime.Options.Install = System.IO.Path.GetFullPath(data);
                if (args.Contains("--prepare")) {
                    string dump = args.Where(a => a.StartsWith("--game=")).Select(a => a.Substring(7)).FirstOrDefault();
                    if (string.IsNullOrWhiteSpace(dump)) throw new ArgumentException("Pass --game=<NUP file>.");
                    var build = new List<string> { "-InstallDirectory", runtime.Options.Install, "-Nup", dump };
                    if (!args.Contains("--dlss")) build.Add("-NoStreamline");
                    runtime.PowerShell("Build-Game.ps1", Console.WriteLine, build.ToArray()).GetAwaiter().GetResult();
                } else {
                    runtime.PowerShell("Start-Baseline.ps1", Console.WriteLine, "-InstallDirectory", runtime.Options.Install,
                        "-Vanilla", "-WaitForExit").GetAwaiter().GetResult();
                }
                return 0;
            } catch (Exception error) {
                Console.Error.WriteLine(error.Message);
                return 1;
            }
        }

        private static int Verify(Runtime runtime)
        {
            var window = new Launcher(runtime);
            for (int page = 0; page < 6; page++) {
                window.ShowPage(page);
                window.Measure(new Size(1080, 740));
                window.Arrange(new Rect(0, 0, 1080, 740));
            }
            window.Close();
            return 0;
        }
    }

    internal sealed class Launcher : Window
    {
        private static Brush Color(string value) { return (Brush)new BrushConverter().ConvertFromString(value); }
        private static readonly Brush BackgroundColor = Color("#101114");
        private static readonly Brush RailColor = Color("#16171B");
        private static readonly Brush Surface = Color("#1B1D22");
        private static readonly Brush ControlColor = Color("#252830");
        private static readonly Brush Line = Color("#343841");
        private static readonly Brush TextColor = Color("#F5F5F7");
        private static readonly Brush Muted = Color("#AFB4C0");
        private static readonly Brush Accent = Color("#AE3049");
        private static readonly Brush Active = Color("#42212A");
        private static readonly Brush Blue = Color("#78C7FF");
        private static readonly GraphicsPreset[] Presets = GraphicsPreset.Load();

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private static readonly Style PickerStyle = (Style)XamlReader.Parse(@"
            <Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBox"">
              <Setter Property=""ItemContainerStyle"">
                <Setter.Value>
                  <Style TargetType=""ComboBoxItem"">
                    <Setter Property=""Padding"" Value=""10,7""/>
                    <Setter Property=""Foreground"" Value=""#F5F5F7""/>
                    <Setter Property=""Template"">
                      <Setter.Value>
                        <ControlTemplate TargetType=""ComboBoxItem"">
                          <Border x:Name=""Item"" Background=""Transparent"" Padding=""{TemplateBinding Padding}"">
                            <ContentPresenter/>
                          </Border>
                          <ControlTemplate.Triggers>
                            <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""Item"" Property=""Background"" Value=""#343841""/></Trigger>
                            <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Item"" Property=""Background"" Value=""#42212A""/></Trigger>
                          </ControlTemplate.Triggers>
                        </ControlTemplate>
                      </Setter.Value>
                    </Setter>
                  </Style>
                </Setter.Value>
              </Setter>
              <Setter Property=""Template"">
                <Setter.Value>
                  <ControlTemplate TargetType=""ComboBox"">
                    <Grid>
                      <ToggleButton Focusable=""False"" ClickMode=""Press"" IsChecked=""{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}"">
                        <ToggleButton.Template>
                          <ControlTemplate TargetType=""ToggleButton"">
                            <Border x:Name=""Face"" Background=""#252830"" BorderBrush=""#343841"" BorderThickness=""1"" CornerRadius=""5"">
                              <Path HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,13,0"" Data=""M0,0 L4,4 8,0"" Stroke=""#78C7FF"" StrokeThickness=""1.5""/>
                            </Border>
                            <ControlTemplate.Triggers>
                              <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Face"" Property=""BorderBrush"" Value=""#78C7FF""/></Trigger>
                              <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""Face"" Property=""BorderBrush"" Value=""#78C7FF""/></Trigger>
                            </ControlTemplate.Triggers>
                          </ControlTemplate>
                        </ToggleButton.Template>
                      </ToggleButton>
                      <ContentPresenter IsHitTestVisible=""False"" Margin=""10,0,31,0"" VerticalAlignment=""Center""
                        Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}"" ContentTemplateSelector=""{TemplateBinding ItemTemplateSelector}""/>
                      <Popup x:Name=""PART_Popup"" Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}"" AllowsTransparency=""True"" Focusable=""False"">
                        <Border Margin=""0,3,0,0"" MinWidth=""{TemplateBinding ActualWidth}"" Background=""#1B1D22"" BorderBrush=""#59616F"" BorderThickness=""1"" CornerRadius=""5"">
                          <ScrollViewer MaxHeight=""300"" CanContentScroll=""True""><ItemsPresenter/></ScrollViewer>
                        </Border>
                      </Popup>
                    </Grid>
                    <ControlTemplate.Triggers>
                      <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.55""/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>");
        private readonly Runtime runtime;
        private readonly StackPanel content = new StackPanel();
        private readonly TextBlock footer;
        private readonly Button[] nav = new Button[6];
        private readonly Button updateLink;
        private Version availableUpdate;
        private readonly ScrollViewer scroller;
        private readonly Border settingsBar;
        private readonly TextBlock settingsStatus;
        private readonly Button saveSettings;
        private TextBlock live;
        private StackPanel setupControls;
        private TextBlock setupFeedback;
        private StackPanel setupProgressPanel;
        private TextBlock setupProgressSummary;
        private TextBlock setupActivity;
        private ProgressBar setupProgressBar;
        private SetupProgress setupProgress;
        private TextBlock playStatus;
        private Button play;
        private bool busy;
        private bool confirmingSettings;
        private int currentPage = -1;
        private System.Action refreshSharedSettings;
        private Func<bool> settingsChanged;
        private System.Action commitSettings;

        private bool HasSettingsChanges
        {
            get { return settingsChanged != null && settingsChanged(); }
        }

        public Launcher(Runtime runtime)
        {
            this.runtime = runtime;
            Title = "Monado Next";
            Width = 1080; Height = 740; MinWidth = 850; MinHeight = 570;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BackgroundColor;
            Foreground = TextColor;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 14;
            UseLayoutRounding = true;
            SourceInitialized += (sender, e) => {
                IntPtr handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                int dark = 1;
                int caption = 0x001b1716, border = 0x00413834, text = 0x00f7f5f5;
                DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
                DwmSetWindowAttribute(handle, 34, ref border, sizeof(int));
                DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
            };
            Activated += (sender, e) => { if (!busy && !confirmingSettings && refreshSharedSettings != null) refreshSharedSettings(); };
            string executable = System.Reflection.Assembly.GetExecutingAssembly().Location;
            using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(executable))
                if (icon != null) Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());

            var shell = new Grid();
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
            shell.ColumnDefinitions.Add(new ColumnDefinition());
            var rail = new DockPanel { Background = RailColor, LastChildFill = false };
            var brand = new StackPanel { Margin = new Thickness(14, 22, 14, 20) };
            var brandTitle = Caption("Monado Next", 22, TextColor, 0, true);
            brandTitle.TextAlignment = TextAlignment.Center;
            brand.Children.Add(brandTitle);
            var mark = Mark(35);
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.Margin = new Thickness(0, 6, 0, 5);
            brand.Children.Add(mark);
            var brandCredit = Caption("Developed by Danekon", 12, Muted);
            brandCredit.TextAlignment = TextAlignment.Center;
            brand.Children.Add(brandCredit);
            DockPanel.SetDock(brand, Dock.Top); rail.Children.Add(brand);
            string[] pages = { "Play", "Graphics", "Controls", "Mods & cheats", "Saves", "Diagnostics" };
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                nav[i] = Action(pages[i], () => { if (index != currentPage) ShowPage(index); });
                nav[i].HorizontalContentAlignment = HorizontalAlignment.Left;
                nav[i].Margin = new Thickness(13, 1, 13, 4);
                DockPanel.SetDock(nav[i], Dock.Top);
                rail.Children.Add(nav[i]);
            }
            var version = Caption("Windows x64  ·  " + Program.ReleaseVersion, 12, Muted);
            version.Margin = new Thickness(22, 0, 14, 20);
            DockPanel.SetDock(version, Dock.Bottom); rail.Children.Add(version);
            updateLink = AsyncAction("Update available", InstallLauncherUpdate, true);
            updateLink.Margin = new Thickness(13, 2, 13, 8);
            updateLink.Visibility = Visibility.Collapsed;
            DockPanel.SetDock(updateLink, Dock.Bottom); rail.Children.Add(updateLink);
            shell.Children.Add(new Border { Background = RailColor, BorderBrush = Line,
                BorderThickness = new Thickness(0, 0, 1, 0), Child = rail });

            var panel = new DockPanel();
            footer = Caption("", 13, Muted);
            footer.Margin = new Thickness(28, 12, 24, 13);
            footer.MaxHeight = 65;
            var status = new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };
            DockPanel.SetDock(status, Dock.Bottom); panel.Children.Add(status);
            settingsStatus = Caption("", 13, Muted);
            settingsStatus.VerticalAlignment = VerticalAlignment.Center;
            saveSettings = Action("Save changes", () => TrySaveSettings(), true);
            saveSettings.Margin = new Thickness(18, 0, 0, 0);
            var settingsActions = new DockPanel { Margin = new Thickness(28, 10, 28, 10) };
            DockPanel.SetDock(saveSettings, Dock.Right);
            settingsActions.Children.Add(saveSettings);
            settingsActions.Children.Add(settingsStatus);
            settingsBar = new Border { Background = Surface, BorderBrush = Line,
                BorderThickness = new Thickness(0, 1, 0, 0), Child = settingsActions,
                Visibility = Visibility.Collapsed };
            DockPanel.SetDock(settingsBar, Dock.Bottom);
            panel.Children.Add(settingsBar);
            content.Margin = new Thickness(30, 24, 30, 26);
            scroller = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            panel.Children.Add(scroller);
            Grid.SetColumn(panel, 1); shell.Children.Add(panel);
            Content = shell;
            ShowPage(0);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (sender, e) => UpdateStatus();
            timer.Start();
            Closed += (sender, e) => timer.Stop();
            Closing += (sender, e) => e.Cancel = !ConfirmSettingsNavigation();
            Loaded += CheckForLauncherUpdateOnLoad;
        }

        private async void CheckForLauncherUpdateOnLoad(object sender, RoutedEventArgs args)
        {
            Loaded -= CheckForLauncherUpdateOnLoad;
            try { await CheckForLauncherUpdate(); }
            catch (System.Net.WebException) { }
            catch (InvalidDataException) { }
            catch (IOException) { }
        }

        private async Task<string> CheckForLauncherUpdate()
        {
            var latest = await Runtime.LatestLauncherVersion();
            bool available = latest > new Version(Program.ReleaseVersion);
            availableUpdate = available ? latest : null;
            if (available) updateLink.Content = "Update to " + latest;
            updateLink.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            return available ? "Monado Next " + latest + " is available. Select Update to install it." :
                "You have the latest Monado Next release.";
        }

        private async Task InstallLauncherUpdate()
        {
            var target = availableUpdate;
            if (target == null) return;
            EnsureStopped();
            if (MessageBox.Show(this, "Download Monado Next " + target + " and restart the launcher when it is ready?",
                "Launcher update", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            if (HasSettingsChanges)
            {
                if (!ConfirmSettingsNavigation()) return;
                ShowPage(currentPage);
            }
            await Run(async () =>
            {
                await Task.Run(() => LauncherUpdater.Install(runtime.Home, target, runtime.Options.Install,
                    message => Dispatcher.BeginInvoke(new System.Action(() => Report(message)))));
                Close();
                return "Launcher updated.";
            }, "Preparing launcher update…");
        }

        private static FrameworkElement Mark(double size)
        {
            var canvas = new Canvas { Width = 48, Height = 48 };
            canvas.Children.Add(new Polygon { Points = new PointCollection { new Point(24, 1), new Point(47, 24),
                new Point(24, 47), new Point(1, 24) }, Fill = Active, Stroke = Accent, StrokeThickness = 1 });
            canvas.Children.Add(new System.Windows.Shapes.Path { Stroke = Blue, StrokeThickness = 3,
                Data = Geometry.Parse("M12,28 L23,12 L26,21 L35,17 L25,36 L22,27 Z") });
            return new Viewbox { Width = size, Height = size, Child = canvas, HorizontalAlignment = HorizontalAlignment.Left };
        }



        private static TextBlock Caption(string text, double size, Brush brush, double top = 0, bool strong = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = brush, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, top, 0, 0), FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal };
        }

        private Button Action(string label, System.Action click, bool primary = false)
        {
            return AsyncAction(label, () => { click(); return Task.FromResult(0); }, primary);
        }

        private Button AsyncAction(string label, Func<Task> click, bool primary = false)
        {
            var button = new Button { Content = label, Padding = new Thickness(15, 9, 15, 9),
                Background = primary ? Accent : ControlColor, Foreground = TextColor,
                BorderBrush = primary ? Accent : Line, BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
            var outline = new FrameworkElementFactory(typeof(Border));
            outline.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            outline.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            outline.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            outline.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            outline.AppendChild(presenter);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = outline };
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, .82)); template.Triggers.Add(hover);
            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, .40)); template.Triggers.Add(disabled);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Control.BorderBrushProperty, Blue)); template.Triggers.Add(focus);
            button.Template = template;
            button.Click += async (sender, e) => {
                if (busy) return;
                try { await click(); } catch (Exception ex) { Report(ex.Message); }
            };
            return button;
        }

        private static WrapPanel Buttons(params UIElement[] items)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            foreach (var item in items)
            {
                ((FrameworkElement)item).Margin = new Thickness(0, 0, 8, 5);
                row.Children.Add(item);
            }
            return row;
        }

        private StackPanel Card(string title, string detail = null)
        {
            var inside = new StackPanel();
            if (title != null) inside.Children.Add(Caption(title, 18, TextColor, 0, true));
            if (detail != null) inside.Children.Add(Caption(detail, 13, Muted, 5));
            content.Children.Add(new Border { Background = Surface, BorderBrush = Line, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(20, 15, 20, 17),
                Margin = new Thickness(0, 13, 0, 0), Child = inside });
            return inside;
        }

        private void Header(string title, string detail = null)
        {
            content.Children.Add(Caption(title, 32, TextColor, 0, true));
            if (detail != null) content.Children.Add(Caption(detail, 14, Muted, 3));
        }

        private static T Row<T>(StackPanel parent, string label, T control) where T : FrameworkElement
        {
            var grid = new Grid { Margin = new Thickness(0, 11, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var caption = Caption(label, 14, TextColor);
            caption.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(caption);
            AutomationName(control, label);
            Grid.SetColumn(control, 1);
            grid.Children.Add(control);
            parent.Children.Add(grid);
            return control;
        }

        private static void AutomationName(DependencyObject elem, string text)
        {
            System.Windows.Automation.AutomationProperties.SetName(elem, text);
        }

        private static ComboBox Select(IEnumerable<string> values, string current)
        {
            var box = new ComboBox { MinHeight = 30, Padding = new Thickness(8, 4, 8, 4), ItemsSource = values,
                Foreground = TextColor, Style = PickerStyle };
            box.SelectedItem = current;
            if (box.SelectedIndex < 0) box.SelectedIndex = 0;
            return box;
        }

        private static TextBox Field(string value, bool readOnly = false)
        {
            return new TextBox { Text = value, Foreground = TextColor, Background = BackgroundColor, BorderBrush = Line,
                IsReadOnly = readOnly, MinHeight = 31, Padding = new Thickness(8, 4, 8, 4) };
        }

        private static CheckBox Toggle(string label, bool selected)
        {
            return new CheckBox { Content = label, IsChecked = selected, Foreground = TextColor, Margin = new Thickness(0, 11, 0, 0) };
        }

        internal void ShowPage(int page)
        {
            if (busy || !ConfirmSettingsNavigation()) return;
            currentPage = page;
            settingsChanged = null;
            commitSettings = null;
            settingsBar.Visibility = Visibility.Collapsed;
            content.Children.Clear();
            scroller.ScrollToTop();
            refreshSharedSettings = null;
            live = null; play = null; playStatus = null;
            setupControls = null; setupFeedback = null; setupProgressPanel = null;
            for (int i = 0; i < nav.Length; i++)
            {
                nav[i].Background = i == page ? Active : RailColor;
                nav[i].Foreground = i == page ? TextColor : Muted;
                nav[i].BorderBrush = i == page ? Accent : RailColor;
            }
            if (page == 0) Home();
            if (page == 1) Graphics();
            if (page == 2) ControlsPage();
            if (page == 3) Mods();
            if (page == 4) Saves();
            if (page == 5) Diagnostics();
            UpdateStatus();
        }

        private void ShowSettingsBar(Func<bool> changed, System.Action save)
        {
            settingsChanged = changed;
            commitSettings = save;
            settingsBar.Visibility = Visibility.Visible;
            RefreshSettingsBar();
        }

        private void RefreshSettingsBar()
        {
            if (commitSettings == null) return;
            bool changed = HasSettingsChanges;
            saveSettings.IsEnabled = changed && !busy;
            settingsStatus.Text = changed ? "Unsaved changes" : "All changes saved";
            settingsStatus.Foreground = changed ? TextColor : Muted;
        }

        private bool TrySaveSettings(TextBlock feedback = null)
        {
            if (!HasSettingsChanges) return true;
            try
            {
                EnsureStopped();
                commitSettings();
                RefreshSettingsBar();
                return true;
            }
            catch (Exception error)
            {
                Report(error.Message);
                if (feedback != null) feedback.Text = error.Message;
                return false;
            }
        }

        private bool ConfirmSettingsNavigation()
        {
            if (!HasSettingsChanges) return true;

            var dialog = new Window { Owner = this, Title = "Unsaved settings",
                WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.Height,
                Width = 460, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                Background = Surface, Foreground = TextColor, FontFamily = FontFamily, FontSize = FontSize };
            var panel = new StackPanel { Margin = new Thickness(24) };
            panel.Children.Add(Caption("Would you like to save your settings?", 19, TextColor, 0, true));
            var feedback = Caption("", 13, TextColor, 7);
            panel.Children.Add(feedback);
            var save = Action("Save changes", () => { if (TrySaveSettings(feedback)) dialog.DialogResult = true; }, true);
            save.IsDefault = true;
            var discard = Action("Discard", () => {
                settingsChanged = null;
                dialog.DialogResult = true;
            });
            var cancel = Action("Keep editing", () => dialog.DialogResult = false);
            cancel.IsCancel = true;
            var actions = Buttons(save, discard, cancel);
            actions.Margin = new Thickness(0, 17, 0, 0);
            panel.Children.Add(actions);
            dialog.Content = panel;
            confirmingSettings = true;
            try { return dialog.ShowDialog() == true; }
            finally { confirmingSettings = false; }
        }

        private void Report(string text)
        {
            var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (setupFeedback != null)
            {
                setupFeedback.Text = lines.FirstOrDefault(line => line.StartsWith("Preflight failed.", StringComparison.Ordinal))
                    ?? lines.FirstOrDefault() ?? "";
                setupFeedback.ToolTip = text;
                footer.Text = "";
                footer.ToolTip = null;
                return;
            }
            footer.Text = string.Join("  ", lines.TakeLastCompatible(3));
            footer.ToolTip = text;
        }

        private async Task Run(Func<Task<string>> work, string message, System.Action refresh = null)
        {
            busy = true;
            Report(message);
            UpdateStatus();
            string result;
            try { result = await work(); }
            catch (Exception ex) { result = ex.Message; }
            finally { busy = false; }
            if (refresh != null) refresh();
            Report(result);
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            RefreshSettingsBar();
            if (play != null)
            {
                bool running = runtime.Running;
                play.IsEnabled = runtime.Ready && !running && !busy;
                playStatus.Text = running ? "Game running" : runtime.Ready ? "Switch 2 Edition 2.0.0 · Ready to play" : "Game setup required";
            }
            if (live != null && runtime.Ready)
                try { live.Text = runtime.Metrics(); }
                catch (IOException) { live.Text = "Waiting for renderer log."; }
            if (setupControls != null) setupControls.IsEnabled = !busy;
            if (setupProgressPanel != null)
            {
                bool installing = busy && setupProgress != null;
                setupProgressPanel.Visibility = installing ? Visibility.Visible : Visibility.Collapsed;
                if (installing)
                {
                    setupProgress.Observe(runtime.ReadBuildStatus(setupProgress.StartedAt));
                    setupProgressSummary.Text = setupProgress.Percent + "%  ·  " + setupProgress.TimeRemaining(DateTimeOffset.UtcNow);
                    setupProgressBar.IsIndeterminate = !setupProgress.HasStatus;
                    setupProgressBar.Value = setupProgress.Percent;
                    setupActivity.Text = setupProgress.Activity;
                }
            }
        }

        private static string PickFolder(string title, string path)
        {
            using (var dialog = new Forms.FolderBrowserDialog { Description = title, SelectedPath = Directory.Exists(path) ? path : "" })
                return dialog.ShowDialog() == Forms.DialogResult.OK ? dialog.SelectedPath : null;
        }

        private string PickFile(string title, string filter)
        {
            var dialog = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        }

        private void Home()
        {
            content.Children.Add(LauncherArt.Create(runtime.Root));
            if (!runtime.Ready)
            {
                Header("Set up Monado Next");
                Installation(Card("Game setup", "Choose your own decrypted Switch 2 Edition 2.0.0 NUP and a folder on a drive with at least 42 GiB free. Setup validates the file, downloads the tools, and builds the game."), true);
                return;
            }

            var intro = new StackPanel { Margin = new Thickness(20, 14, 20, 15) };
            playStatus = Caption("", 13, Blue, 0, true); intro.Children.Add(playStatus);
            play = AsyncAction("Play game", () => Launch(false), true);
            play.MinWidth = 132;
            intro.Children.Add(Buttons(play, AsyncAction("Play without mods", () => Launch(true))));
            content.Children.Add(new Border { Background = Surface, CornerRadius = new CornerRadius(9),
                BorderBrush = Line, BorderThickness = new Thickness(1), Child = intro });

            var setup = new StackPanel { Margin = new Thickness(16, 2, 16, 14) };
            content.Children.Add(new Expander { Header = "Installation", Foreground = TextColor,
                FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 0),
                Content = setup });
            Installation(setup, false);
        }

        private string InstallationFolder
        {
            get { return string.IsNullOrWhiteSpace(runtime.Options.Install)
                ? System.IO.Path.Combine(runtime.Home, "Game files") : runtime.Options.Install; }
        }

        private void Installation(StackPanel setup, bool firstRun)
        {
            var form = new StackPanel();
            setupControls = form;
            setup.Children.Add(form);
            string dump = runtime.Options.Dump;
            var input = Row(form, "Game data (.nup)", Field(File.Exists(dump) ? dump : "Choose your NUP file", true));
            input.ToolTip = dump;
            var install = Row(form, "Installation folder", Field(InstallationFolder, true));
            install.ToolTip = InstallationFolder;
            var build = AsyncAction(firstRun ? "Validate and build" : "Build game", () => Build(false), firstRun);
            build.IsEnabled = File.Exists(dump);
            form.Children.Add(Buttons(
                Action("Choose NUP", () => {
                    string file = PickFile("Select Xenoblade Chronicles DE Switch 2 Edition 2.0.0", "NUP container|*.nup");
                    if (file == null) return;
                    runtime.Options.Dump = file;
                    runtime.Save();
                    input.Text = file;
                    input.ToolTip = file;
                    build.IsEnabled = true;
                }),
                Action("Choose install folder", () => {
                    string folder = PickFolder("Choose a Monado Next installation folder", InstallationFolder);
                    if (folder == null) return;
                    runtime.Options.Install = folder;
                    runtime.Save();
                    ShowPage(0);
                })));
            var dlss = Toggle("Install NVIDIA DLSS Super Resolution and Frame Generation (optional, RTX only)", runtime.Options.DownloadDlss);
            dlss.Click += (sender, e) => { runtime.Options.DownloadDlss = dlss.IsChecked == true; runtime.Save(); };
            form.Children.Add(dlss);
            form.Children.Add(firstRun ? Buttons(build) : Buttons(AsyncAction("Validate", () => Build(true)), build));

            setupProgressPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
            setupProgressSummary = Caption("", 13, TextColor, 0, true);
            setupProgressBar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 9,
                Margin = new Thickness(0, 7, 0, 0), Foreground = Blue, Background = ControlColor, BorderBrush = Line };
            AutomationName(setupProgressBar, "Installation progress");
            setupActivity = Caption("", 13, Muted, 7);
            setupProgressPanel.Children.Add(setupProgressSummary);
            setupProgressPanel.Children.Add(setupProgressBar);
            setupProgressPanel.Children.Add(setupActivity);
            setup.Children.Add(setupProgressPanel);
            if (firstRun)
            {
                setupFeedback = Caption("", 13, TextColor, 7);
                setup.Children.Add(setupFeedback);
            }
        }

        private async Task Build(bool verify)
        {
            if (!File.Exists(runtime.Options.Dump)) { Report("Choose a NUP file that Windows can access."); return; }
            string install = InstallationFolder;
            if (!verify)
            {
                runtime.Options.Install = install;
                runtime.Save();
            }
            var args = new List<string> { "-InstallDirectory", install, "-Nup", runtime.Options.Dump };
            if (verify) args.Add("-CheckOnly");
            if (!runtime.Options.DownloadDlss) args.Add("-NoStreamline");
            bool built = false;
            if (!verify) setupProgress = new SetupProgress(runtime.Options.DownloadDlss);
            try
            {
                await Run(async () => {
                    string details = await runtime.PowerShell("Build-Game.ps1", args.ToArray());
                    if (verify) return details;
                    if (!runtime.Ready) throw new InvalidOperationException("Setup finished without the files needed to play. Check setup/setup.log in the installation folder.");
                    built = true;
                    return "Setup complete. Select Play game.";
                }, verify ? "Validating the NUP…" : "", () => { if (built) ShowPage(0); });
            }
            finally { setupProgress = null; }
            if (built && IsLoaded)
                MessageBox.Show(this, "Installation is complete. Select Play game to start.", "Ready to play",
                    MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task Launch(bool vanilla)
        {
            if (!runtime.Ready || runtime.Running) { Report("A ready installation and a closed game are required."); return; }
            await Run(async () => {
                if (runtime.Options.AutoBackup) await runtime.LocalData("backup", "--label", "before-play");
                bool clean = vanilla || runtime.Options.Profile == "Vanilla" || !LocalFiles.ValidName(runtime.Options.Profile)
                    || !Directory.Exists(runtime.ProfileMods);
                var args = new List<string> { "-InstallDirectory", runtime.Options.Install };
                if (clean) args.Add("-Vanilla");
                else {
                    args.Add("-ModDirectory"); args.Add(runtime.ProfileMods);
                    var disabled = System.IO.Path.Combine(runtime.ProfileMods, ".disabled.txt");
                    if (File.Exists(disabled)) { args.Add("-DisabledMods"); args.Add(string.Join(",", File.ReadAllLines(disabled))); }
                }
                await runtime.PowerShell("Start-Baseline.ps1", args.ToArray());
                return clean ? "Started with vanilla game content." : "Started with profile " + runtime.Options.Profile + ".";
            }, "Starting the game…");
        }

        private bool RequireInstall()
        {
            if (runtime.Ready) return true;
            Card("Game setup required", "Open Play and choose an installation.");
            return false;
        }

        private void EnsureStopped()
        {
            if (runtime.Running) throw new InvalidOperationException("Close this game session before changing these files.");
        }

        private void Graphics()
        {
            Header("Graphics", "Settings apply the next time the game starts.");
            if (!RequireInstall()) return;
            var ini = new Ini(runtime.RunPath("nxrt.ini"));
            var controls = new Ini(runtime.RunPath("controls.ini"));
            var presetPanel = Card("Graphics preset", "Sets the output target and window scaling. The game can adjust its internal resolution.");
            var tiles = new UniformGrid { Columns = Presets.Length, Margin = new Thickness(0, 12, -7, 0) };
            presetPanel.Children.Add(tiles);
            var presetDetail = Caption("", 13, Muted, 7);
            presetPanel.Children.Add(presetDetail);
            var panel = Card("Display & image");
            Func<string, bool> hasPlugin = name => File.Exists(runtime.RunPath("user", "streamline", name));
            bool hasDlss = new[] { "sl.interposer.dll", "sl.common.dll", "sl.dlss.dll" }.All(hasPlugin);
            bool hasDlssG = hasDlss && new[] { "sl.dlss_g.dll", "nvngx_dlssg.dll", "sl.reflex.dll", "sl.pcl.dll" }.All(hasPlugin);
            Func<Tuple<DateTime, DateTime>> readVersion = () => Tuple.Create(
                File.GetLastWriteTimeUtc(runtime.RunPath("nxrt.ini")), File.GetLastWriteTimeUtc(runtime.RunPath("controls.ini")));
            var version = readVersion();
            var resolution = GraphicsRow(panel, "Target resolution", ini.Get("am", "resolution", ""),
                Choice("", "Game default", "Use the game's default resolution. Individual scenes can choose a lower size."),
                Choice("1280x720", "720p  ·  1280 × 720", "Requests the smallest output size for lighter rendering."),
                Choice("1920x1080", "1080p  ·  1920 × 1080", "Requests a lighter output size. A good starting point if busy scenes stutter."),
                Choice("2560x1440", "1440p  ·  2560 × 1440", "Requests a sharper picture on a 1440p display. The game can still render some scenes at a lower size."),
                Choice("3840x2160", "4K  ·  3840 × 2160", "Requests the highest output size here. The game can use lower resolutions and resize the picture."));
            var window = GraphicsRow(panel, "Screen mode", controls.Get("display", "window_mode", "windowed"),
                Choice("windowed", "Windowed", "Play in a resizable window on your desktop."),
                Choice("borderless", "Borderless fullscreen", "Fill the screen and switch to other apps quickly."),
                Choice("exclusive", "Exclusive fullscreen", "Give the game its own fullscreen display mode."));
            var upscaler = GraphicsRow(panel, "Image upscaling", ini.Get("nvnhle", "upscaler", "console"),
                Choice("console", "Automatic (recommended)", hasDlss
                    ? "Let the game choose when to upscale. It can use NVIDIA DLSS on this installation."
                    : "Use the game's automatic scaling. The renderer can fall back to AMD FSR when DLSS is unavailable."),
                Choice("dlss", "NVIDIA DLSS Super Resolution", hasDlss
                    ? "Reconstructs detail from previous frames on RTX GPUs."
                    : "Requires a GeForce RTX GPU and the optional NVIDIA DLSS download under Installation."),
                Choice("fsr1", "AMD FSR 1", "Upscales each frame on its own and works across GPU brands. Fine details can shimmer in motion."),
                Choice("off", "Basic scaling", "Resizes the image without DLSS or FSR sharpening. It can look softer at low internal resolutions."));
            var frameGenerationChoices = new List<GraphicsChoice> {
                Choice("off", "Off (default)", "Shows the frames the game renders, up to its standard 60 FPS target."),
                Choice("fsr3", "AMD FSR 3.1 2×",
                    "Adds a display frame between game frames on a monitor set to 120 Hz or faster. The game keeps its usual timing. Best near 60 FPS with Smooth and fast window resizing. Restart to apply."),
            };
            if (Environment.GetEnvironmentVariable("MONADO_NEXT_ENABLE_DLSSG_UI") != "0") {
                for (int multiplier = 2; multiplier <= 4; multiplier++) {
                    string scaleLabel = multiplier.ToString(CultureInfo.InvariantCulture);
                    frameGenerationChoices.Add(Choice("dlss" + scaleLabel, "NVIDIA DLSS " + scaleLabel + "×",
                        "Use Automatic or DLSS upscaling on a compatible RTX GPU. Requires 120 Hz or faster. " +
                        (multiplier * 60) + " Hz shows all frames at 60 FPS. Immediate presentation can cause tearing. Restart to apply."));
                }
            }
            var frameGeneration = GraphicsRow(panel, "Frame generation", ini.Get("nvnhle", "frame_generation", "off"),
                frameGenerationChoices.ToArray());

            var details = new StackPanel { Margin = new Thickness(0, 6, 0, 1) };
            panel.Children.Add(new Expander {
                Header = "Advanced graphics", Foreground = TextColor, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 14, 0, 3), Content = details
            });
            var sceneResolution = GraphicsRow(details, "Internal resolution", ini.Get("nvnhle", "scene_resolution", "dynamic"),
                Choice("dynamic", "Game default", "Allow the game to lower its 3D resolution under load."),
                Choice("high", "Higher dynamic resolution", "Raise the game's requested dynamic resolution minimum. Individual render passes can still use other sizes."),
                Choice("full", "Request fixed resolution", "Asks the game to disable dynamic resolution. The 3D scene can still render below your display resolution."));
            var motionBlur = GraphicsRow(details, "Motion blur", ini.Get("nvnhle", "motion_blur", "game"),
                Choice("game", "Game default", "Keep the game's usual motion blur."),
                Choice("off", "Off", "Disable the game's camera and object motion blur."));
            var effects = GraphicsRow(details, "Effects detail", ini.Get("nvnhle", "effects_quality", "game"),
                Choice("game", "Game default", "Keep the game's shadow and reflection effects."),
                Choice("reduced", "Reduced effects", "Use a lighter shadow mask and turn off screen-space reflections to help busy scenes."));
            var anisotropy = GraphicsRow(details, "Anisotropic filtering", ini.Get("nvnhle", "anisotropy", "X16"),
                Choice("Default", "Game default", "Keep the game's own texture filtering."),
                Choice("Automatic", "Automatic", "Let the renderer choose the texture filtering boost."),
                Choice("X2", "2×", "Gentle filtering boost for textures seen at an angle."),
                Choice("X4", "4×", "A moderate boost for angled textures."),
                Choice("X8", "8×", "A stronger boost for angled textures."),
                Choice("X16", "16×", "The highest boost, capped by the graphics card. This is the port's default."));
            var sync = GraphicsRow(details, "Screen refresh", ini.Get("nvnhle", "vsync", "mailbox"),
                Choice("mailbox", "Display the newest frame (default)", "Waits for the display to refresh and uses the newest completed frame. Vulkan calls this Mailbox."),
                Choice("fifo", "Standard VSync", "Waits for the display to refresh and shows frames in order to avoid tearing. Vulkan calls this FIFO."),
                Choice("immediate", "Show frames immediately", "Sends each completed frame without waiting for the display. This can reduce delay but may tear."));
            var scale = GraphicsRow(details, "Window resizing", ini.Get("nvnhle", "window_filter", "bilinear"),
                Choice("bilinear", "Smooth and fast (Bilinear)", "A simple, fast filter that can soften edges when the game image is resized."),
                Choice("bicubic", "More detail (Bicubic)", "Uses more neighbouring pixels to keep detail when resizing the completed image."),
                Choice("lanczos", "Sharp resizing (Lanczos)", "Keeps fine edges sharp. High-contrast edges can show a faint halo."),
                Choice("fsr", "Sharpen a larger window (FSR)", "Enlarges and sharpens the completed picture. Frame generation pauses with this resizing filter."),
                Choice("sgsr", "Lightweight sharpening (SGSR)", "Keeps edges clearer with a small graphics cost. Frame generation pauses with this resizing filter."),
                Choice("area", "Shrink to a smaller window (Area)", "Averages pixels when shrinking the picture to help reduce aliasing."));
            var model = GraphicsRow(details, "DLSS model", ini.Get("nvnhle", "dlss_model", "K"),
                Choice("K", "Recommended (Preset K)", "Use the model selected by this port. Leave this here unless you are comparing DLSS results."),
                Choice("default", "Let NVIDIA choose", "Use the default model selected by the installed NVIDIA DLSS library."),
                Choice("J", "Alternative model (Preset J)", "An optional NVIDIA model to compare for image clarity and stability."),
                Choice("L", "Alternative model (Preset L)", "An optional NVIDIA model to compare for image clarity and stability."),
                Choice("M", "Alternative model (Preset M)", "An optional NVIDIA model to compare for image clarity and stability."));
            var presetButtons = Presets.Select(preset => {
                var button = Action(preset.Name, () => {
                    resolution.SelectedValue = preset.Resolution;
                    scale.SelectedValue = preset.Filter;
                });
                var label = new StackPanel();
                label.Children.Add(Caption(preset.Name, 15, TextColor, 0, true));
                label.Children.Add(Caption((preset.Height == "2160" ? "4K" : preset.Height + "p") + " target", 12, Muted, 4));
                button.Content = label;
                button.Margin = new Thickness(0, 0, 7, 0);
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
                AutomationName(button, preset.Name + " graphics preset");
                tiles.Children.Add(button);
                return button;
            }).ToArray();
            System.Action refreshPreset = () => {
                var match = Presets.FirstOrDefault(preset =>
                    string.Equals(preset.Resolution, (string)resolution.SelectedValue, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(preset.Filter, (string)scale.SelectedValue, StringComparison.OrdinalIgnoreCase));
                presetDetail.Text = match == null ? "Custom output and scaling." : match.Detail;
                for (int i = 0; i < Presets.Length; i++) {
                    bool active = Presets[i] == match;
                    presetButtons[i].Background = active ? Active : ControlColor;
                    presetButtons[i].BorderBrush = active ? Accent : Line;
                }
            };
            resolution.SelectionChanged += (sender, e) => refreshPreset();
            scale.SelectionChanged += (sender, e) => refreshPreset();
            refreshPreset();
            System.Action refreshModel = () => model.IsEnabled = hasDlss &&
                ((string)upscaler.SelectedValue == "console" || (string)upscaler.SelectedValue == "dlss");
            upscaler.SelectionChanged += (sender, e) => refreshModel();
            refreshModel();
            var graphicsKeys = new Dictionary<ComboBox, string> {
                { sceneResolution, "scene_resolution" }, { motionBlur, "motion_blur" },
                { effects, "effects_quality" },
                { anisotropy, "anisotropy" }, { sync, "vsync" }, { scale, "window_filter" },
                { upscaler, "upscaler" }, { frameGeneration, "frame_generation" }, { model, "dlss_model" },
            };
            var fields = graphicsKeys.Keys.Concat(new[] { resolution, window }).ToArray();
            var saved = fields.ToDictionary(box => box, SelectedChoice);
            Func<ComboBox, bool> changed = box => saved[box] != SelectedChoice(box);
            foreach (var box in fields)
                box.SelectionChanged += (sender, e) => RefreshSettingsBar();
            refreshSharedSettings = () => { if (!HasSettingsChanges && !version.Equals(readVersion())) ShowPage(1); };
            ShowSettingsBar(() => fields.Any(changed), () => {
                if (changed(upscaler) && SelectedChoice(upscaler) == "dlss" && !hasDlss)
                    throw new InvalidOperationException("Install the optional NVIDIA DLSS component under Installation first.");
                if ((changed(frameGeneration) || changed(scale)) && SelectedChoice(frameGeneration) != "off" &&
                    (SelectedChoice(scale) == "fsr" || SelectedChoice(scale) == "sgsr"))
                    throw new InvalidOperationException("For frame generation, choose Bilinear, Bicubic, Lanczos or Area in Advanced graphics under Window resizing.");
                if ((changed(frameGeneration) || changed(upscaler)) &&
                    SelectedChoice(frameGeneration).StartsWith("dlss", StringComparison.Ordinal)) {
                    if (!hasDlssG)
                        throw new InvalidOperationException("Install the optional NVIDIA component to use DLSS Frame Generation.");
                    if (SelectedChoice(upscaler) != "console" && SelectedChoice(upscaler) != "dlss")
                        throw new InvalidOperationException("For DLSS Frame Generation, choose Automatic or NVIDIA DLSS under Image upscaling.");
                }
                bool sharedSettingsChanged = !version.Equals(readVersion());
                var edited = graphicsKeys.Where(pair => changed(pair.Key)).ToArray();
                if (changed(resolution) || edited.Length != 0) {
                    var config = new Ini(runtime.RunPath("nxrt.ini"));
                    if (changed(resolution))
                        config.Set("am", "resolution", resolution.SelectedIndex == 0 ? null : SelectedChoice(resolution));
                    foreach (var pair in edited) config.Set("nvnhle", pair.Value, SelectedChoice(pair.Key));
                    config.Save();
                }
                if (changed(window)) {
                    var gameControls = new Ini(runtime.RunPath("controls.ini"));
                    gameControls.Set("display", "window_mode", SelectedChoice(window));
                    gameControls.Save();
                }
                if (!sharedSettingsChanged) version = readVersion();
                saved = fields.ToDictionary(box => box, SelectedChoice);
                Report("Graphics settings saved for the next launch.");
            });
        }

        private sealed class GraphicsChoice
        {
            public string Value { get; set; }
            public string Label { get; set; }
            public string Help { get; set; }
            public override string ToString() { return Label; }
        }

        private static GraphicsChoice Choice(string value, string label, string help)
        {
            return new GraphicsChoice { Value = value, Label = label, Help = help };
        }

        private static string SelectedChoice(ComboBox box)
        {
            var choice = box.SelectedItem as GraphicsChoice;
            return choice == null ? null : choice.Value;
        }

        private static ComboBox GraphicsRow(Panel parent, string label, string current, params GraphicsChoice[] choices)
        {
            var saved = choices.FirstOrDefault(option => string.Equals(option.Value, current, StringComparison.OrdinalIgnoreCase));
            if (saved == null && current.Length != 0)
            {
                saved = Choice(current, current + " (current)", "This value was already saved in the game configuration.");
                choices = choices.Concat(new[] { saved }).ToArray();
            }
            var row = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
            parent.Children.Add(row);
            var options = new ComboBox { MinHeight = 31, Padding = new Thickness(8, 4, 8, 4), ItemsSource = choices,
                Foreground = TextColor, Style = PickerStyle,
                DisplayMemberPath = "Label", SelectedValuePath = "Value" };
            Row(row, label, options);
            var help = Caption("", 13, Muted, 5);
            help.Margin = new Thickness(200, 5, 0, 0);
            row.Children.Add(help);
            options.SelectionChanged += (sender, e) => {
                var selected = options.SelectedItem as GraphicsChoice;
                help.Text = selected == null ? "" : selected.Help;
                options.ToolTip = help.Text;
                System.Windows.Automation.AutomationProperties.SetHelpText(options, help.Text);
            };
            options.SelectedValue = saved == null ? choices[0].Value : saved.Value;
            if (options.SelectedIndex < 0) options.SelectedIndex = 0;
            return options;
        }

        private static bool On(string value) { return value == "1" || value == "true"; }

        private static string Number(TextBox box, double low, double high, string name)
        {
            double value;
            if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                double.IsNaN(value) || value < low || value > high)
                throw new InvalidOperationException(name + " must be between " + low + " and " + high + ".");
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private void ControlsPage()
        {
            Header("Controls", "Tune device prompts and the game’s input mappings.");
            if (!RequireInstall()) return;
            var config = new Ini(runtime.RunPath("controls.ini"));
            var pad = Card("Controller & mouse");
            var style = GraphicsRow(pad, "Button prompts", config.Get("prompts", "style", "auto"),
                Choice("auto", "Automatic (recommended)", "The F1 guide follows your active device. In-game icons use the last device you played with when the game starts."),
                Choice("switch", "Nintendo Switch", "Use the original Nintendo Switch button icons."),
                Choice("xbox", "Xbox", "Show Xbox icons in supported menus and HUD prompts when the game starts."),
                Choice("playstation", "PlayStation", "Show PlayStation icons in supported menus and HUD prompts when the game starts."),
                Choice("keyboard", "Keyboard and mouse", "Show mapped keyboard and mouse inputs in supported menus and HUD prompts when the game starts."));
            var left = Row(pad, "Left stick dead zone", Field(config.Get("pad", "deadzone", "0.1")));
            var right = Row(pad, "Right stick dead zone", Field(config.Get("pad", "right_deadzone", "0.1")));
            var sens = Row(pad, "Controller aim sensitivity", Field(config.Get("pad", "look_sens", "1")));
            var mouse = Row(pad, "Mouse camera sensitivity", Field(config.Get("mouse", "alt_sensitivity", "2")));
            var rumble = Toggle("Controller vibration", On(config.Get("pad", "rumble", "1"))); pad.Children.Add(rumble);
            var padLine = Caption("", 13, Muted, 10); pad.Children.Add(padLine);
            Func<DateTime> readVersion = () => File.GetLastWriteTimeUtc(runtime.RunPath("controls.ini"));
            var version = readVersion();
            Func<string[]> readFields = () => new[] { left.Text, right.Text, sens.Text, mouse.Text,
                rumble.IsChecked == true ? "1" : "0", SelectedChoice(style) };
            var saved = readFields();
            style.SelectionChanged += (sender, e) => RefreshSettingsBar();
            foreach (var field in new[] { left, right, sens, mouse })
                field.TextChanged += (sender, e) => RefreshSettingsBar();
            rumble.Checked += (sender, e) => RefreshSettingsBar();
            rumble.Unchecked += (sender, e) => RefreshSettingsBar();
            refreshSharedSettings = () => { if (!HasSettingsChanges && version != readVersion()) ShowPage(2); };
            ShowSettingsBar(() => !saved.SequenceEqual(readFields()), () => {
                var values = readFields();
                bool sharedSettingsChanged = version != readVersion();
                var settings = new Ini(runtime.RunPath("controls.ini"));
                if (saved[0] != values[0]) settings.Set("pad", "deadzone", Number(left, 0, .95, "Left stick dead zone"));
                if (saved[1] != values[1]) settings.Set("pad", "right_deadzone", Number(right, 0, .95, "Right stick dead zone"));
                if (saved[2] != values[2]) settings.Set("pad", "look_sens", Number(sens, .05, 10, "Controller aim sensitivity"));
                if (saved[3] != values[3]) settings.Set("mouse", "alt_sensitivity", Number(mouse, .05, 10, "Mouse camera sensitivity"));
                if (saved[4] != values[4]) settings.Set("pad", "rumble", values[4]);
                if (saved[5] != values[5]) settings.Set("prompts", "style", values[5]);
                settings.Save();
                if (!sharedSettingsChanged) version = readVersion();
                saved = values;
                Report("Input settings saved.");
            });
            pad.Children.Add(Buttons(Action("Detect XInput controllers", () => padLine.Text = Pads.Status())));

            var bindings = Card("Button mappings", "Change one keyboard, mouse or controller binding at a time.");
            var key = Row(bindings, "Key or mouse button", Field("E"));
            var action = Row(bindings, "Keyboard action", Select(new[] { "btn_a", "btn_b", "btn_x", "btn_y", "btn_l", "btn_r",
                "btn_zl", "btn_zr", "btn_plus", "btn_minus", "move_forward", "move_back", "move_left", "move_right", "dpad_up",
                "dpad_down", "dpad_left", "dpad_right", "look_up", "look_down", "look_left", "look_right" }, "btn_a"));
            var button = Row(bindings, "Controller button", Select(new[] { "south", "east", "west", "north",
                "left_shoulder", "right_shoulder", "left_trigger", "right_trigger", "start", "back", "left_stick", "right_stick",
                "dpad_up", "dpad_down", "dpad_left", "dpad_right" }, "south"));
            var output = Row(bindings, "Controller output", Select(new[] { "default", "A", "B", "X", "Y", "L", "R", "ZL", "ZR",
                "PLUS", "MINUS", "LSTICK", "RSTICK", "UP", "DOWN", "LEFT", "RIGHT" }, "default"));
            bindings.Children.Add(Buttons(Action("Bind key", () => {
                EnsureStopped();
                string name = key.Text.Trim();
                if (!Regex.IsMatch(name, @"^[A-Za-z0-9][A-Za-z0-9 _-]{0,30}$"))
                    throw new InvalidOperationException("Enter an SDL key name, such as E, Space, Left Ctrl or Mouse1.");
                var settings = new Ini(runtime.RunPath("controls.ini"));
                settings.Set("bindings.all", name, (string)action.SelectedItem); settings.Save();
                Report(name + " is bound to " + action.SelectedItem + ".");
            }), Action("Bind controller button", () => {
                EnsureStopped();
                var settings = new Ini(runtime.RunPath("controls.ini"));
                settings.Set("padmap", (string)button.SelectedItem, (string)output.SelectedItem); settings.Save();
                Report("Controller binding saved.");
            }), Action("Open controls file", () => Open(runtime.RunPath("controls.ini")))));
        }

        private void Mods()
        {
            Header("Mods & cheats", "Profiles apply at startup. Vanilla starts with original game content.");
            if (!RequireInstall()) return;
            if (runtime.HasCurrentGameHooks)
                Card("Built-in cheats", "Press F1 in the game and open Cheats. Options start off and are saved for this installation.");
            else {
                var native = Card("Built-in cheats", "Rebuild your existing installation to add the new cheats to F1.");
                native.Children.Add(Buttons(File.Exists(runtime.Options.Dump)
                    ? AsyncAction("Rebuild game", () => { EnsureStopped(); return Build(false); })
                    : Action("Open game setup", () => ShowPage(0))));
            }
            var profile = Card("Mod profile");
            var names = new[] { "Vanilla" }.Concat(LocalFiles.Folders(runtime.DataPath("profiles")).Where(LocalFiles.ValidName)).ToArray();
            if (!names.Contains(runtime.Options.Profile)) runtime.Options.Profile = "Vanilla";
            var select = Row(profile, "Active profile", Select(names, runtime.Options.Profile));
            select.SelectionChanged += (sender, e) => {
                if (select.SelectedItem == null) return;
                runtime.Options.Profile = (string)select.SelectedItem; runtime.Save(); ShowPage(3);
            };
            var name = Row(profile, "New profile name", Field(""));
            profile.Children.Add(Buttons(Action("Create profile", () => {
                string value = name.Text.Trim();
                if (!LocalFiles.ValidName(value) || value.Equals("Vanilla", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Use a distinct name with letters, numbers, spaces, dots, hyphens or underscores.");
                string path = runtime.DataPath("profiles", value);
                if (Directory.Exists(path)) throw new InvalidOperationException("A profile with that name already exists.");
                Directory.CreateDirectory(System.IO.Path.Combine(path, "mods"));
                runtime.Options.Profile = value; runtime.Save(); ShowPage(3);
            })));
            if (runtime.Options.Profile == "Vanilla") return;

            var imports = Card("Import", "Import loose base-game RomFS replacements or build-matched cheats. Enable compatible cheats in F1 after starting with this profile.");
            var packageName = Row(imports, "Package name", Field(""));
            imports.Children.Add(Buttons(AsyncAction("Import RomFS folder", async () => {
                EnsureStopped();
                string folder = PickFolder("Select the folder containing romfs", runtime.Options.Install);
                if (folder != null) await Run(() => runtime.LocalData("import-romfs", runtime.Options.Profile, packageName.Text.Trim(), folder),
                    "Checking RomFS paths…", () => ShowPage(3));
            }), AsyncAction("Import cheat file", async () => {
                EnsureStopped();
                string file = PickFile("Select the build-matched Atmosphère cheat file", "Cheat text|*.txt");
                if (file != null) await Run(() => runtime.LocalData("import-cheats", runtime.Options.Profile, packageName.Text.Trim(), file),
                    "Checking cheat build…", () => ShowPage(3));
            })));
            var checks = Card("Installed packages");
            string mods = runtime.ProfileMods;
            string disabledFile = System.IO.Path.Combine(mods, ".disabled.txt");
            string enabledCheats = System.IO.Path.Combine(mods, ".cheats_enabled.tsv");
            var disabled = new HashSet<string>(File.Exists(disabledFile) ? File.ReadAllLines(disabledFile) : new string[0]);
            var enabled = new HashSet<string>(File.Exists(enabledCheats) ? File.ReadAllLines(enabledCheats) : new string[0]);
            var toggles = new Dictionary<string, CheckBox>();
            var cheatToggles = new Dictionary<string, CheckBox>();
            foreach (string mod in LocalFiles.Folders(mods).Where(LocalFiles.ValidName))
            {
                var box = Toggle(mod, !disabled.Contains(mod));
                toggles.Add(mod, box); checks.Children.Add(box);
                string cheatDir = System.IO.Path.Combine(mods, mod, "cheats");
                if (!Directory.Exists(cheatDir)) continue;
                foreach (var file in Directory.GetFiles(cheatDir, "*.txt"))
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"^\[([^\]\r\n\t]+)\]\s*$", RegexOptions.Multiline))
                {
                    string title = mod + "\t" + match.Groups[1].Value;
                    if (cheatToggles.ContainsKey(title)) continue;
                    var toggle = Toggle(match.Groups[1].Value, enabled.Contains(title));
                    toggle.IsEnabled = false;
                    toggle.Margin = new Thickness(20, 6, 0, 0);
                    cheatToggles.Add(title, toggle); checks.Children.Add(toggle);
                }
            }
            if (toggles.Count == 0) { checks.Children.Add(Caption("No packages in this profile.", 13, Muted, 5)); return; }
            var remove = Row(checks, "Package to remove", Select(toggles.Keys, toggles.Keys.First()));
            checks.Children.Add(Buttons(Action("Save enabled packages", () => {
                EnsureStopped();
                LocalFiles.Write(disabledFile, string.Join("\n", toggles.Where(p => p.Value.IsChecked != true).Select(p => p.Key)));
                Report("Profile saved for the next launch.");
            }, true), AsyncAction("Remove package", async () => {
                EnsureStopped();
                await Run(() => runtime.LocalData("remove-mod", runtime.Options.Profile, (string)remove.SelectedItem),
                    "Moving the package to the removed mods folder…", () => ShowPage(3));
            })));
        }

        private void Saves()
        {
            Header("Saves", "Keep recoverable snapshots of this installation’s saves.");
            if (!RequireInstall()) return;
            var panel = Card("Save backups");
            var auto = Toggle("Back up saves before each launch", runtime.Options.AutoBackup);
            auto.Click += (sender, e) => { runtime.Options.AutoBackup = auto.IsChecked == true; runtime.Save(); };
            panel.Children.Add(auto);
            var current = Row(panel, "Snapshot", Select(LocalFiles.Folders(runtime.DataPath("save-backups")).Reverse(), ""));
            panel.Children.Add(Buttons(AsyncAction("Back up now", async () => {
                EnsureStopped(); await Run(() => runtime.LocalData("backup"), "Copying save files…", () => ShowPage(4));
            }, true), AsyncAction("Restore selected", async () => {
                EnsureStopped();
                if (current.SelectedItem == null) throw new InvalidOperationException("Select a backup first.");
                if (MessageBox.Show(this, "Restore this snapshot? The current save will be backed up first.", "Restore saves",
                    MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                await Run(() => runtime.LocalData("restore", (string)current.SelectedItem), "Restoring saves…", () => ShowPage(4));
            }), Action("Open save folder", () => Open(runtime.RunPath("save")))));
        }

        private void Diagnostics()
        {
            Header("Diagnostics");
            var updates = Card("Launcher updates");
            updates.Children.Add(AsyncAction("Check for launcher updates", () =>
                Run(CheckForLauncherUpdate, "Checking Monado Next releases…")));
            if (!RequireInstall()) return;
            var metrics = Card("Renderer");
            live = Caption("", 14, Accent, 7); metrics.Children.Add(live);
            metrics.Children.Add(Buttons(Action("Open renderer log", () => Open(runtime.RunPath("user", "log", "eden_log.txt"))),
                Action("Open setup log", () => Open(runtime.RunPath("setup", "setup.log"))),
                Action("Save report", ExportReport)));
            var maintenance = Card("Maintenance", "Archiving the cache keeps a backup and forces shader compilation on the next run.");
            maintenance.Children.Add(Buttons(AsyncAction("Archive Vulkan shader cache", async () => {
                EnsureStopped(); await Run(() => runtime.LocalData("archive-cache"), "Archiving shader cache…");
            }), AsyncAction("Check runtime updates", () => Run(async () => {
                string tag = await Runtime.CheckUpdate();
                return tag == "v0.1.0" ? "The pinned runtime matches Duck912’s latest release." :
                    "Duck912’s latest release is " + tag + ". This build still uses v0.1.0.";
            }, "Checking the upstream release…"))));
        }

        private void ExportReport()
        {
            var dialog = new SaveFileDialog { Filter = "Text report|*.txt", FileName = "Monado Next diagnostic.txt" };
            if (dialog.ShowDialog(this) != true) return;
            var ini = new Ini(runtime.RunPath("nxrt.ini"));
            string resolution = ini.Get("am", "resolution", "game default");
            var settings = new[] { "upscaler", "scene_resolution", "effects_quality", "vsync", "frame_generation" }
                .Select(key => key + "=" + ini.Get("nvnhle", key, "default"));
            string log = runtime.RunPath("user", "log", "eden_log.txt");
            string tail = LocalFiles.Tail(log, 512000);
            string geometry = "";
            if (File.Exists(log)) {
                using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream)) {
                    var head = new char[256 * 1024];
                    var startup = new string(head, 0, reader.ReadBlock(head, 0, head.Length));
                    geometry = Regex.Match(startup, @"\[nvn\] geometry protection: [^\r\n]+").Value;
                }
            }
            var lines = tail.Split('\n');
            var frameStats = lines.Where(s => Regex.IsMatch(s,
                @"last 600 presents|\[nvn\] fg:|DLSS Frame Generation probe|DLSS-G disabled|LogUpscaleStage|LogNetworkReplacement|device.?lost", RegexOptions.IgnoreCase)).TakeLastCompatible(36);
            var warnings = lines.Where(s => Regex.IsMatch(s,
                "error|warn", RegexOptions.IgnoreCase)).TakeLastCompatible(48);
            string relevant = string.Join("\n", new[] { geometry }.Concat(frameStats).Concat(warnings).Distinct());
            foreach (var personal in new[] { runtime.Options.Install, runtime.Options.Dump, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
                if (!string.IsNullOrWhiteSpace(personal)) relevant = Regex.Replace(relevant, Regex.Escape(personal), "<local path>", RegexOptions.IgnoreCase);
            LocalFiles.Write(dialog.FileName, "Monado Next " + Program.ReleaseVersion + "\r\n" + runtime.Metrics() +
                "\r\nConfigured resolution=" + resolution + ", " + string.Join(", ", settings) + "\r\n" + relevant);
            Report("Diagnostic report saved locally.");
        }

        private static void Open(string path)
        {
            if (!Directory.Exists(path) && !File.Exists(path)) throw new InvalidOperationException("This file or folder has not been created yet.");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }

    internal static class Sequence
    {
        public static IEnumerable<T> TakeLastCompatible<T>(this IEnumerable<T> source, int length)
        {
            var items = source.ToArray();
            return items.Skip(Math.Max(0, items.Length - length));
        }
    }
}
