using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace ZuruiPointer
{
    internal sealed class FakeInput : IInput
    {
        public uint Now, Last;
        public int Attempts;
        public bool Readable = true;
        public MoveResult Result = MoveResult.Sent;

        public bool TryRead(out uint last, out uint now)
        {
            last = Last;
            now = Now;
            return Readable;
        }

        public MoveResult Move(uint expectedLast)
        {
            if (Last != expectedLast) throw new Exception("Stale input");
            Attempts++;
            return Result;
        }
    }

    internal static class Checks
    {
        private static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("FAIL " + name);
            Console.WriteLine("PASS " + name);
        }

        public static void Main(string[] args)
        {
            var input = new FakeInput { Now = 119999 };
            var pointer = new Pointer(input);
            Check(pointer.Poll() == State.Ready && input.Attempts == 0, "before threshold");
            input.Last = 119999;
            input.Now = 120000;
            Check(pointer.Poll() == State.Ready && input.Attempts == 0, "normal activity postpones motion");
            input.Now = 239999;
            Check(pointer.Poll() == State.Checking && input.Attempts == 1, "two-minute threshold");
            input.Last = input.Now;
            input.Now += 1000;
            Check(pointer.Poll() == State.Ready && pointer.LastConfirmed.HasValue, "observed input");
            pointer.Toggle();
            input.Now += 300000;
            Check(pointer.Poll() == State.Paused && input.Attempts == 1, "pause");
            pointer.Toggle();
            input.Result = MoveResult.Deferred;
            Check(pointer.Poll() == State.Waiting, "defer while dragging");
            input.Result = MoveResult.Failed;
            Check(pointer.Poll() == State.Failed, "partial or denied injection");
            input.Now += 14999;
            Check(pointer.Poll() == State.Failed && input.Attempts == 3, "rate limit failures");
            input.Now++;
            input.Result = MoveResult.Sent;
            Check(pointer.Poll() == State.Checking && input.Attempts == 4, "retry");
            input.Now += 3000;
            var before = pointer.LastConfirmed;
            Check(pointer.Poll() == State.Unconfirmed && input.Attempts == 4, "no idle reset");
            input.Last = input.Now += 10000;
            Check(pointer.Poll() == State.Ready && pointer.LastConfirmed == before, "exclude late manual input");
            input.Readable = false;
            input.Now += 150000;
            Check(pointer.Poll() == State.Unavailable && input.Attempts == 4, "read failure");
            Check(Pointer.Elapsed(40000, uint.MaxValue - 79999) == 120000, "32-bit tick rollover");
            Check(Pointer.Elapsed(501, 502) == 0, "future tick");
            input = new FakeInput();
            pointer = new Pointer(input);
            for (uint sec = 0; sec <= 3600; sec++)
            {
                input.Now = sec * 1000;
                if (pointer.Poll() == State.Checking) input.Last = input.Now;
            }
            Check(input.Attempts == 30, "one hour idle simulation");
            foreach (int width in new[] { 1280, 1920, 2560, 3840, 5120, 7680, 11520, 65536 })
            {
                for (int i = 0; i < width; i++)
                {
                    int normalized = Coordinates.Absolute(i - 1920, -1920, width);
                    if ((long)normalized * width / 65536 != i) throw new Exception("pixel round trip");
                }
            }
            Check(Coordinates.Absolute(-1921, -1920, 3840) == -1 &&
                  Coordinates.Absolute(1920, -1920, 3840) == -1 &&
                  Coordinates.Absolute(0, 0, 0) == -1, "multi-monitor mapping and invalid bounds");
            Check(Coordinates.Neighbour(-1, 0) == -2 && Coordinates.Neighbour(-1920, 0) == -1919,
                  "stay inside monitor");
            foreach (var screen in new[] { (left:-1920, right:0, top:-180, bottom:900),
                                            (left:0, right:3840, top:0, bottom:2160) })
            {
                foreach (int edge in new[] { screen.left, screen.right - 1 })
                foreach (int y in new[] { screen.top, screen.bottom - 1 })
                {
                    int neighbor = Coordinates.Neighbour(edge, screen.right);
                    int Pixel(int x, int origin, int span) =>
                        origin + (int)(((long)Coordinates.Absolute(x, origin, span) * span) >> 16);
                    Check(neighbor >= screen.left && neighbor < screen.right && Math.Abs(neighbor - edge) == 1
                          && Pixel(neighbor, -1920, 5760) == neighbor && Pixel(edge, -1920, 5760) == edge
                          && Pixel(y, -180, 2340) == y, $"corner round trip ({edge}, {y})");
                }
            }
            var motion = WindowsInput.Motion(123, 456);
            Check(motion.Type == 0 && motion.Mouse.Flags == 0xe001 && motion.Mouse.Data == 0 &&
                  motion.Mouse.X == 123 && motion.Mouse.Y == 456, "only absolute mouse motion");
            Check(Marshal.SizeOf<WindowsInput.Input>() == (IntPtr.Size == 8 ? 40 : 28), "INPUT layout");

            input = new FakeInput { Now = 120000 };
            pointer = new Pointer(input);
            Check(!pointer.Paused && Pointer.Tooltip(State.Ready).Contains("ON"), "start enabled");
            pointer.Locked = true;
            Check(pointer.Poll() == State.Waiting && input.Attempts == 0, "lock suppresses motion");
            pointer.Toggle();
            pointer.Locked = false;
            input.Now += 3600000;
            Check(pointer.Poll() == State.Paused && input.Attempts == 0 &&
                  Pointer.Tooltip(State.Paused).Contains("OFF"), "stay disabled across unlock");
            input.Last = input.Now;
            pointer.Toggle();
            input.Now += 119999;
            Check(pointer.Poll() == State.Ready && input.Attempts == 0, "wait after resume click");
            input.Now++;
            Check(pointer.Poll() == State.Checking && input.Attempts == 1, "resume after two minutes");
            pointer.Toggle();
            Check(!new Pointer(input).Paused, "restart always enabled");
            foreach (State state in Enum.GetValues(typeof(State)))
                Check(Pointer.Tooltip(state).Length <= 63, $"tray text length {state}");
            if (args.Length == 0) return;
            using var pe = new PEReader(File.OpenRead(args[0]));
            var header = pe.PEHeaders;
            Check(header.PEHeader.Subsystem == Subsystem.WindowsGui && header.CorHeader.Flags == CorFlags.ILOnly
                && header.CorHeader.EntryPointTokenOrRelativeVirtualAddress != 0, "AnyCPU Windows GUI");
            Check(header.PEHeader.ResourceTableDirectory.Size > 0, "embedded resources");
            var md = pe.GetMetadataReader();
            Check(md.GetString(md.GetAssemblyDefinition().Name) == "PointerAssist", "application name");
            Check(Enum.GetValues<State>().All(s => Pointer.Tooltip(s).StartsWith("Pointer Assist")), "tray branding");
            var resources = md.ManifestResources.Select(r => md.GetString(md.GetManifestResource(r).Name)).ToArray();
            Check(resources.Contains("ZuruiPointer.pointer.ico") && resources.Contains("ZuruiPointer.paused.ico"), "both tray icons embedded");
            var types = md.TypeDefinitions.Select(t => md.GetString(md.GetTypeDefinition(t).Name)).ToArray();
            Check(types.Contains("TrayContext") && types.Contains("Flyout") && !types.Contains("Dashboard") && !types.Contains("Settings"), "tray flyout without old settings");
            var refs = md.AssemblyReferences.Select(r => md.GetString(md.GetAssemblyReference(r).Name));
            Check(!refs.Except(new[] { "mscorlib", "System", "System.Core", "System.Drawing", "System.Windows.Forms", "PresentationCore", "PresentationFramework", "WindowsBase", "System.Xaml" }).Any(),
                  "framework assemblies only");
        }
    }
}
