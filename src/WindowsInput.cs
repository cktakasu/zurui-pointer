using System;
using System.Runtime.InteropServices;

namespace ZuruiPointer
{
    internal sealed class WindowsInput : IInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInput { public uint Size, Tick; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public uint Size;
            public Rect Monitor, Work;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MouseInput
        {
            public int X, Y;
            public uint Data, Flags, Time;
            public UIntPtr ExtraInfo;
        }

        // A nested struct preserves the native alignment of the INPUT union.
        [StructLayout(LayoutKind.Sequential)]
        internal struct Input
        {
            public uint Type;
            public MouseInput Mouse;
        }

        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
        [DllImport("kernel32.dll")] private static extern uint GetTickCount();
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, [In] Input[] events, int size);

        public bool TryRead(out uint last, out uint now)
        {
            var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
            bool ok = GetLastInputInfo(ref info);
            last = info.Tick;
            now = GetTickCount();
            return ok;
        }

        private static bool ButtonHeld()
        {
            // Left, right, middle, X1 and X2. Never send clicks or keystrokes.
            foreach (int button in new[] { 1, 2, 4, 5, 6 })
                if (GetAsyncKeyState(button) < 0) return true;
            return false;
        }

        internal static Input Motion(int x, int y)
        {
            const uint move = 0x0001, noCoalesce = 0x2000, virtualDesk = 0x4000, absolute = 0x8000;
            return new Input
            {
                Type = 0, // INPUT_MOUSE
                Mouse = new MouseInput { X = x, Y = y, Flags = move | noCoalesce | virtualDesk | absolute }
            };
        }

        public MoveResult Move(uint expectedLast)
        {
            // Read physical pixels even on a mixed-DPI multi-monitor desktop.
            IntPtr previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
            if (previous == IntPtr.Zero) return MoveResult.Failed;
            try
            {
                if (!GetCursorPos(out Point p) || ButtonHeld()) return MoveResult.Deferred;
                var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
                if (!GetMonitorInfoW(MonitorFromPoint(p, 0), ref info) ||
                    info.Monitor.Right - info.Monitor.Left < 2) return MoveResult.Failed;

                int left = GetSystemMetrics(76), top = GetSystemMetrics(77);
                int width = GetSystemMetrics(78), height = GetSystemMetrics(79);
                int next = Coordinates.Neighbour(p.X, info.Monitor.Right);
                int x = Coordinates.Absolute(p.X, left, width);
                int y = Coordinates.Absolute(p.Y, top, height);
                int target = Coordinates.Absolute(next, left, width);
                if (x < 0 || y < 0 || target < 0) return MoveResult.Failed;

                var events = new[] { Motion(target, y), Motion(x, y) };
                if (!TryRead(out uint last, out _) || last != expectedLast || ButtonHeld() ||
                    !GetCursorPos(out Point current) || current.X != p.X || current.Y != p.Y)
                    return MoveResult.Deferred;

                return SendInput(2, events, Marshal.SizeOf<Input>()) == 2
                    ? MoveResult.Sent : MoveResult.Failed;
            }
            finally { SetThreadDpiAwarenessContext(previous); }
        }
    }
}
