// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MonadoNext;

internal static class SettingsVerification
{
    [STAThread]
    private static int Main(string[] args)
    {
        string fixture = Path.Combine(args[1], Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        foreach (var marker in new[] { "xcde.exe", "launch.env", "xc2_rt.dll" })
            File.WriteAllText(Path.Combine(fixture, marker), "");
        string graphics = Path.Combine(fixture, "nxrt.ini");
        string input = Path.Combine(fixture, "controls.ini");
        File.WriteAllText(graphics, "[am]\nresolution = 1920x1080\n[nvnhle]\ngeometry_compatibility = off\n");
        File.WriteAllText(input, "[pad]\ndeadzone = 0.1\n");
        var runtime = new Runtime(args[0], "") { Options = new Settings { Install = fixture } };
        var launch = new Launcher(runtime);
        launch.ShowPage(1);
        var bar = Member<Border>(launch, "settingsBar");
        var button = Member<Button>(launch, "saveSettings");
        var scroller = Member<ScrollViewer>(launch, "scroller");
        Require(bar.Visibility == Visibility.Visible, "Graphics has a save bar");
        Require(ReferenceEquals(bar.Parent, scroller.Parent), "Bar is outside the scrolling content");
        Require(!button.IsEnabled, "Save is disabled at the saved values");
        Require(!Children<TextBlock>(scroller.Content as DependencyObject)
            .Any(label => label.Text == "Geometry compatibility"), "Geometry protection is automatic");
        Require(!ChoiceBox(scroller, "FSR 3.1").Items.Cast<object>().Any(item =>
            item.ToString().Contains("Experimental") || item.ToString().Contains("Preview")),
            "Frame generation choices have release labels");
        var resolution = Children<ComboBox>(scroller.Content as DependencyObject)
            .Single(box => box.Items.Cast<object>().Any(item => item.ToString().Contains("2560 × 1440")));
        resolution.SelectedValue = "2560x1440";
        Require(button.IsEnabled, "A graphics change enables Save");
        resolution.SelectedValue = "1920x1080";
        Require(!button.IsEnabled, "Restoring the original value clears the draft");
        resolution.SelectedValue = "2560x1440";
        var concurrent = new Ini(graphics);
        concurrent.Set("nvnhle", "geometry_compatibility", "on");
        concurrent.Save();
        Require(Commit(launch), "Graphics save succeeds");
        var savedGraphics = new Ini(graphics);
        Require(savedGraphics.Get("am", "resolution", "") == "2560x1440", "Graphics setting persisted");
        Require(savedGraphics.Get("nvnhle", "geometry_compatibility", "") == "on", "Unrelated external setting preserved");
        Require(!button.IsEnabled, "Successful save clears the draft");
        if (Environment.GetEnvironmentVariable("MONADO_NEXT_ENABLE_DLSSG_UI") != "0") {
            ComboBox fg = ChoiceBox(scroller, "FSR 3.1");
            fg.SelectedValue = "dlss2";
            Require(!Commit(launch) && button.IsEnabled, "Missing NVIDIA files leave an editable draft");
            fg.SelectedValue = "off";
            var plugins = Directory.CreateDirectory(Path.Combine(fixture, "user", "streamline"));
            foreach (string plugin in new[] { "sl.interposer", "sl.common", "sl.dlss", "sl.dlss_g",
                                             "nvngx_dlssg", "sl.reflex", "sl.pcl" })
                File.WriteAllText(Path.Combine(plugins.FullName, plugin + ".dll"), "");
            launch.ShowPage(2);
            launch.ShowPage(1);
            fg = ChoiceBox(scroller, "FSR 3.1");
            foreach (string mode in new[] { "dlss2", "dlss3", "dlss4", "fsr3", "off" }) {
                fg.SelectedValue = mode;
                Require(button.IsEnabled && Commit(launch) &&
                        new Ini(graphics).Get("nvnhle", "frame_generation", "") == mode, "Saved " + mode);
            }
            fg.SelectedValue = "dlss3";
            var scaler = ChoiceBox(scroller, "Basic scaling");
            scaler.SelectedValue = "off";
            Require(!Commit(launch) && button.IsEnabled, "Basic scaling cannot silently disable DLSS generation");
            fg.SelectedValue = "fsr3";
            Require(Commit(launch), "FSR generation accepts basic scaling");
        }
        launch.ShowPage(2);
        Require(bar.Visibility == Visibility.Visible, "Controls has a save bar");
        var deadzone = Children<TextBox>(scroller.Content as DependencyObject).First();
        deadzone.Text = "invalid";
        Require(button.IsEnabled, "An input change enables Save");
        Require(!Commit(launch), "Invalid input cannot be saved");
        Require(button.IsEnabled, "Failed save keeps the draft");
        Require(new Ini(input).Get("pad", "deadzone", "") == "0.1", "Failed save leaves file alone");
        deadzone.Text = "0.2";
        Require(Commit(launch), "A corrected input can be saved");
        Require(new Ini(input).Get("pad", "deadzone", "") == "0.2", "Input setting persisted");
        launch.ShowPage(5);
        Require(bar.Visibility == Visibility.Collapsed, "Diagnostics has no save bar");
        launch.Close();
        return 0;
    }

    private static ComboBox ChoiceBox(ScrollViewer scroller, string label)
    {
        return Children<ComboBox>(scroller.Content as DependencyObject)
            .Single(box => box.Items.Cast<object>().Any(item => item.ToString().Contains(label)));
    }

    private static T Member<T>(Launcher launch, string name)
    {
        return (T)typeof(Launcher).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(launch);
    }

    private static bool Commit(Launcher launch)
    {
        var save = typeof(Launcher).GetMethod("TrySaveSettings", BindingFlags.Instance | BindingFlags.NonPublic);
        return (bool)save.Invoke(launch, new object[] { null });
    }

    private static IEnumerable<T> Children<T>(DependencyObject element) where T : DependencyObject
    {
        if (element is T) yield return (T)element;
        foreach (var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>())
            foreach (T match in Children<T>(child)) yield return match;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }
}
