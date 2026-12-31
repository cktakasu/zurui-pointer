using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms = System.Windows.Forms;

namespace ZuruiPointer
{
    public partial class Flyout : Window
    {
        internal event Action ToggleRequested;
        internal bool Exiting;
        private bool? previous;

        public Flyout()
        {
            InitializeComponent();
            Deactivated += (s,e) => { if (!Exiting && IsVisible) Hide(); };
            PreviewKeyDown += (s,e) => { if (e.Key == System.Windows.Input.Key.Escape) Hide(); };
            Closing += (s,e) => { if (!Exiting) { e.Cancel = true; Hide(); } };
        }

        private void SwitchClicked(object sender, RoutedEventArgs e) => ToggleRequested?.Invoke();

        internal void RenderMode(bool enabled)
        {
            if (previous == enabled) return;
            previous = enabled;
            Switch.IsChecked = enabled;
            Status.Text = enabled ? "自動移動中" : "一時停止中";
            Dot.Fill = enabled ? Brush("#007866") : Brush("#5A6477");
            Sky.Color = Brush(enabled ? "#87DACA" : "#202A55").Color;
            Horizon.Color = Brush(enabled ? "#FFF5CA" : "#AEACDB").Color;
            Far.Fill = Brush(enabled ? "#87C99C" : "#737FAB");
            Middle.Fill = Brush(enabled ? "#389D86" : "#465883");
            Near.Fill = Brush(enabled ? "#086961" : "#253653");
            Sun.Visibility = enabled ? Visibility.Visible : Visibility.Hidden;
            Moon.Visibility = enabled ? Visibility.Hidden : Visibility.Visible;
            Plane.RenderTransform = new RotateTransform(enabled ? 0 : 23, 162, 41);
            if (IsVisible && SystemParameters.ClientAreaAnimation)
                Plane.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(180)));
        }

        private static SolidColorBrush Brush(string color) =>
            new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

        internal void OpenAtTray()
        {
            if (IsVisible) { Hide(); return; }
            var mouse = Forms.Cursor.Position;
            var area = Forms.Screen.FromPoint(mouse).WorkingArea;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            Left = Math.Max(area.Left / scale, Math.Min(mouse.X / scale - Width / 2, area.Right / scale - Width));
            Top = area.Bottom / scale - Height;
            Show();
            Activate();
        }
    }
}
