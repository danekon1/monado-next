// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MonadoNext
{
    internal static class LauncherArt
    {
        private static readonly Color Black = Color.FromRgb(12, 14, 21);
        private static readonly Color Blue = Color.FromRgb(113, 212, 255);
        private static readonly Color Red = Color.FromRgb(237, 66, 95);

        public static FrameworkElement Create(string root)
        {
            var scene = new Canvas { Width = 800, Height = 334, ClipToBounds = true };
            scene.Background = new RadialGradientBrush(Color.FromRgb(44, 35, 53), Black)
            {
                Center = new Point(.54, .58), GradientOrigin = new Point(.54, .58),
                RadiusX = .62, RadiusY = .84
            };
            Draw(scene, "M0,274 L800,123 M0,302 L800,151", null, Brush(Blue), 1, .12);
            Draw(scene, "M0,151 L800,309 M0,172 L800,330", null, Brush(Red), 1, .14);
            for (int i = 0; i < 36; i++)
            {
                double x = 70 + (i * 151) % 661;
                double y = 116 + (i * 37) % 196;
                var spark = new Ellipse { Width = 1 + i % 3, Height = 1 + i % 3,
                    Fill = Brush(i % 4 == 0 ? Red : Blue), Opacity = .17 + (i % 4) * .08 };
                Place(scene, spark, x, y);
            }

            Place(scene, new TextBlock
            {
                Text = "Xenoblade Chronicles Definitive Edition Switch 2 Edition",
                Foreground = Brush(Color.FromRgb(218, 225, 240)), Width = 800, TextAlignment = TextAlignment.Center,
                FontSize = 18, FontWeight = FontWeights.SemiBold
            }, 0, 20);
            var wordmark = System.IO.Path.Combine(root, "docs", "monado-next-wordmark.png");
            if (File.Exists(wordmark))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(wordmark, UriKind.Absolute);
                bitmap.EndInit();
                var image = new Image { Source = bitmap, Width = 404, Height = 102, Stretch = Stretch.Uniform };
                System.Windows.Automation.AutomationProperties.SetName(image, "Monado Next");
                Place(scene, image, 198, 39);
            }
            else
            {
                Place(scene, new TextBlock { Text = "MONADO NEXT", Foreground = Brushes.White,
                    Width = 800, TextAlignment = TextAlignment.Center, FontSize = 41,
                    FontWeight = FontWeights.Bold }, 0, 56);
            }

            var orbitPlane = new Canvas { Width = 800, Height = 334 };
            var planeTransform = new TransformGroup();
            planeTransform.Children.Add(new ScaleTransform(1.72, .49, 400, 221));
            planeTransform.Children.Add(new RotateTransform(-15, 400, 221));
            orbitPlane.RenderTransform = planeTransform;
            scene.Children.Add(orbitPlane);
            Draw(orbitPlane, "M290,221 A110,110 0 1 1 510,221 A110,110 0 1 1 290,221",
                null, Brush(Blue), 1, .22);
            var rear = LightSweep(orbitPlane, false);

            var sword = new Canvas { Width = 276, Height = 108, RenderTransformOrigin = new Point(.5, .5),
                RenderTransform = new RotateTransform(-27) };
            Place(scene, sword, 262, 163);
            var metal = new LinearGradientBrush(Color.FromRgb(255, 110, 115), Color.FromRgb(86, 13, 39), 83);
            Draw(sword, "M23,46 L59,46 L67,25 L92,24 L114,14 L231,11 L270,47 L237,64 L117,78 L95,92 L67,85 L54,63 L23,63 L10,76 L3,67 L11,54 L3,42 L10,32 Z",
                metal, Brush(Color.FromRgb(255, 128, 152)), 1.6, 1);
            Draw(sword, "M114,24 L229,19 L258,47 L229,53 L117,63 L107,52 Z",
                Brush(Color.FromRgb(27, 26, 40)), Brush(Color.FromRgb(155, 55, 83)), 1.1, 1);
            Draw(sword, "M122,43 L224,33 L246,45 L220,48 L123,56", null, Brush(Blue), 2.4, .92);
            Draw(sword, "M31,52 L56,52 M28,57 L48,57 M120,68 L230,56", null, Brush(Blue), 1.1, .72);
            var core = new Ellipse { Width = 46, Height = 46, Fill = Brush(Black), Stroke = Brush(Blue), StrokeThickness = 2.6 };
            Place(sword, core, 67, 27);
            Place(sword, new Ellipse { Width = 32, Height = 32, Fill = new RadialGradientBrush(
                Color.FromRgb(204, 253, 255), Color.FromRgb(23, 106, 176)), Opacity = .95 }, 74, 34);
            Draw(sword, "M82,54 L89,40 L91,49 L100,45 L91,61 L89,54 Z", Brushes.White, null, 0, .92);

            // A second plane puts the light in front of the blade for part of each turn.
            var frontPlane = new Canvas { Width = 800, Height = 334, RenderTransform = planeTransform };
            scene.Children.Add(frontPlane);
            var front = LightSweep(frontPlane, true);
            var view = new Viewbox { Child = scene, MaxHeight = 334, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Stretch, IsHitTestVisible = false };
            Window owner = null;
            bool moving = false;
            EventHandler updateMotion = (sender, args) =>
            {
                bool animate = view.IsVisible && owner != null && owner.IsActive &&
                    owner.WindowState != WindowState.Minimized && SystemParameters.ClientAreaAnimation;
                if (animate == moving) return;
                moving = animate;
                if (moving)
                {
                    Animate(rear, 0, 360);
                    Animate(front, 172, 532);
                    return;
                }
                foreach (var sweep in new[] { rear, front })
                    sweep.BeginAnimation(RotateTransform.AngleProperty, null);
            };
            view.Loaded += (sender, args) =>
            {
                owner = Window.GetWindow(view);
                if (owner == null) return;
                owner.Activated += updateMotion;
                owner.Deactivated += updateMotion;
                owner.StateChanged += updateMotion;
                updateMotion(view, EventArgs.Empty);
            };
            view.Unloaded += (sender, args) =>
            {
                if (owner == null) return;
                owner.Activated -= updateMotion;
                owner.Deactivated -= updateMotion;
                owner.StateChanged -= updateMotion;
                owner = null;
                updateMotion(view, EventArgs.Empty);
            };
            return new Border { Child = view, Background = Brush(Black), CornerRadius = new CornerRadius(8),
                BorderBrush = Brush(Color.FromRgb(48, 54, 68)), BorderThickness = new Thickness(1),
                ClipToBounds = true, Margin = new Thickness(0, 0, 0, 13) };
        }

        private static RotateTransform LightSweep(Canvas target, bool front)
        {
            var track = new Canvas { Width = 800, Height = 334 };
            var rotation = new RotateTransform(front ? 172 : 0, 400, 221);
            track.RenderTransform = rotation;
            target.Children.Add(track);
            string arc = front ? "M451,123 A110,110 0 0 1 510,221" : "M346,317 A110,110 0 0 1 290,221";
            var color = Brush(front ? Blue : Red);
            Draw(track, arc, null, color, 12, .14);
            Draw(track, arc, null, color, 5, .38);
            Draw(track, arc, null, color, 2, .95);
            var light = new Ellipse { Width = 7, Height = 7, Fill = Brushes.White, Opacity = .91 };
            Place(track, light, front ? 506.5 : 286.5, 217.5);
            return rotation;
        }

        private static void Animate(RotateTransform rotation, double from, double to)
        {
            var animation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(9))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            Timeline.SetDesiredFrameRate(animation, 30);
            rotation.BeginAnimation(RotateTransform.AngleProperty, animation);
        }

        private static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static void Place(Canvas parent, FrameworkElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            parent.Children.Add(element);
        }

        private static void Draw(Canvas parent, string data, Brush fill, Brush stroke, double width, double opacity)
        {
            parent.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data), Fill = fill, Stroke = stroke, StrokeThickness = width,
                StrokeLineJoin = PenLineJoin.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = opacity
            });
        }
    }
}
