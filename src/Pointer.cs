using System;

namespace ZuruiPointer
{
    internal enum State { Ready, Paused, Waiting, Checking, Failed, Unconfirmed, Unavailable }
    internal enum MoveResult { Sent, Deferred, Failed }

    internal interface IInput
    {
        bool TryRead(out uint last, out uint now);
        MoveResult Move(uint expectedLast);
    }

    internal sealed class Pointer
    {
        private const uint Interval = 120_000;
        public volatile bool Locked;

        public static string Tooltip(State state) => "Pointer Assist  " + (state switch
        {
            State.Paused => "OFF ・ クリックで操作",
            State.Failed => "ON ・ 移動失敗、再試行待ち",
            State.Unavailable => "ON ・ 入力時刻を取得できません",
            State.Unconfirmed => "ON ・ 入力の更新を確認できません",
            _ => "ON ・ クリックで操作"
        });

        private readonly IInput input;
        private uint? sentFrom;
        private uint attemptedAt;
        private State state;
        public DateTime? LastConfirmed { get; private set; }
        public bool Paused => state == State.Paused;

        public Pointer(IInput input) => this.input = input;

        public void Toggle()
        {
            sentFrom = null;
            state = Paused ? State.Ready : State.Paused;
        }

        // GetLastInputInfo uses a wrapping 32-bit millisecond clock. A slightly
        // future timestamp is possible, and must not trigger an immediate move.
        internal static uint Elapsed(uint now, uint last)
        {
            uint delta = unchecked(now - last);
            return delta > int.MaxValue ? 0 : delta;
        }

        public State Poll()
        {
            if (Paused) return state;
            if (Locked) return State.Waiting;
            if (!input.TryRead(out uint last, out uint now)) return State.Unavailable;

            if (sentFrom.HasValue)
            {
                if (last != sentFrom.Value)
                {
                    // A much later physical input does not confirm the last move.
                    if (unchecked(last - attemptedAt) <= 3000)
                        LastConfirmed = DateTime.Now.AddMilliseconds(-(double)Elapsed(now, last));
                    sentFrom = null;
                }
                else if (Elapsed(now, attemptedAt) < Interval)
                {
                    return state = Elapsed(now, attemptedAt) < 3000 ? State.Checking : State.Unconfirmed;
                }
                else sentFrom = null;
            }

            uint idle = Elapsed(now, last);
            if (idle < Interval) return state = State.Ready;
            if (state == State.Failed && Elapsed(now, attemptedAt) < 15000) return state;

            attemptedAt = now;
            switch (input.Move(last))
            {
                case MoveResult.Sent:
                    sentFrom = last;
                    return state = State.Checking;
                case MoveResult.Deferred:
                    return state = State.Waiting;
                default:
                    return state = State.Failed;
            }
        }
    }

    internal static class Coordinates
    {
        // Use the centre of the pixel's range in Windows' 16-bit absolute space.
        public static int Absolute(int pixel, int origin, int span)
        {
            long offset = (long)pixel - origin;
            if (span < 1 || span > 65536 || offset < 0 || offset >= span) return -1;
            return (int)(((offset * 2 + 1) * 32768) / span);
        }

        public static int Neighbour(int x, int right) => x + 1 < right ? x + 1 : x - 1;
    }
}
