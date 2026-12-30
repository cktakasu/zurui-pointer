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
                using (var tray = new TrayContext()) Application.Run(tray);
            }
        }
    }

    internal sealed class TrayContext : ApplicationContext
    {
        private readonly Pointer pointer = new Pointer(new WindowsInput());
        private readonly Icon active = new Icon(typeof(TrayContext), "pointer.ico");
        private readonly Icon paused = new Icon(typeof(TrayContext), "paused.ico");
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };

        public TrayContext()
        {
            menu.Items.Add("終了", null, (s, e) => ExitThread());
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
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
            tray.Icon = pointer.Paused ? paused : active;
            tray.Text = Pointer.Tooltip(pointer.Paused ? State.Paused : State.Ready);
            timer.Enabled = !pointer.Paused;
        }

        private void SessionChanged(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) pointer.Locked = true;
            if (e.Reason == SessionSwitchReason.SessionUnlock) pointer.Locked = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.SessionSwitch -= SessionChanged;
                timer.Dispose();
                tray.Dispose();
                menu.Dispose();
                active.Dispose();
                paused.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
