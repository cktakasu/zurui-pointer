using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZuruiPointer
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            using (var mutex = new Mutex(false, @"Local\ZuruiPointer.C4500F86", out bool first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                var app = new System.Windows.Application
                {
                    ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
                };
                using (var tray = new TrayContext()) app.Run();
            }
        }
    }

    internal sealed class TrayContext : IDisposable
    {
        private readonly Pointer pointer = new Pointer(new WindowsInput());
        private readonly Icon active = new Icon(typeof(TrayContext), "pointer.ico");
        private readonly Icon paused = new Icon(typeof(TrayContext), "paused.ico");
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };

        private readonly Flyout flyout = new Flyout();

        public TrayContext()
        {
            menu.Items.Add("終了", null, (s, e) =>
            {
                flyout.Exiting = true;
                System.Windows.Application.Current.Shutdown();
            });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                flyout.OpenAtTray();
            };
            flyout.ToggleRequested += () =>
            {
                pointer.Toggle();
                UpdateMode();
            };
            SystemEvents.SessionSwitch += SessionChanged;
            timer.Tick += (s, e) =>
            {
                var text = Pointer.Tooltip(pointer.Poll());
                if (tray.Text != text) tray.Text = text;
            };
            UpdateMode();
            tray.Visible = true;
        }

        private void UpdateMode()
        {
            flyout.RenderMode(!pointer.Paused);
            tray.Icon = pointer.Paused ? paused : active;
            tray.Text = Pointer.Tooltip(pointer.Paused ? State.Paused : State.Ready);
            timer.Enabled = !pointer.Paused;
        }

        private void SessionChanged(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                pointer.Locked = true;
                flyout.Dispatcher.BeginInvoke(new Action(() => { if (flyout.IsVisible) flyout.Hide(); }));
            }
            if (e.Reason == SessionSwitchReason.SessionUnlock) pointer.Locked = false;
        }

        public void Dispose()
        {
            SystemEvents.SessionSwitch -= SessionChanged;
            timer.Dispose();
            tray.Dispose();
            menu.Dispose();
            active.Dispose();
            paused.Dispose();
        }
    }
}
