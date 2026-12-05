namespace Hacek.Api.Features.Game.Domain;

/// <summary>
/// The room scheduler's two primitives over <see cref="RoomState"/>. The Room arms ONE timer at
/// <see cref="Next"/> and posts a TickCmd when it fires; the Tick handler must clear or move every deadline that
/// is due (≤ Now) — a deadline left in the past would re-fire (the Room then backs off to Now + 100 ms).
/// Adding a deadline field to RoomState = adding it to both methods here.
/// </summary>
public static class Deadlines
{
    /// <summary>Earliest pending deadline, or null. While paused only the lifetime deadlines count.</summary>
    public static DateTimeOffset? Next(RoomState s, GameOptions o)
    {
        DateTimeOffset? best = null;
        void Consider(DateTimeOffset? t)
        {
            if (t is { } v && (best is null || v < best))
                best = v;
        }

        // Lifetime (never shifted, also while paused).
        Consider(s.ExpiresAt);
        if (s.EndedAt is { } ended)
            Consider(ended.AddMinutes(o.EndedLingerMinutes));
        if (s.Pause.IsPaused)
            return best;

        Consider(s.PhaseEndsAt);                       // video → quiz auto-start, quiz → hard reveal
        Consider(s.Quiz.StepEndsAt);                   // intro / results / gap / shop / shop gap
        if (s.Quiz.Current is { Ended: false } round)
            Consider(round.EndsAt);
        foreach (var p in s.Probes.Open)
            Consider(p.ExpiresAt);
        foreach (var p in s.Probes.Pending)
            Consider(p.DueAt);
        Consider(s.Probes.NextScanAt);
        foreach (var a in s.Asks)
            Consider(a.ExpiresAt);
        foreach (var c in s.Chests)
            Consider(c.ExpiresAt);
        Consider(s.Emoji.FlushAt);
        return best;
    }

    /// <summary>Resume: shifts every deadline still in the future at <paramref name="pausedAt"/> by
    /// <paramref name="delta"/> (realtime.ts "A pause shifts every deadline still in the future"). Past
    /// timestamps (logs, answers, JoinedAt) and lifetime deadlines are not touched.</summary>
    public static void ShiftForPause(RoomState s, TimeSpan delta, DateTimeOffset pausedAt)
    {
        DateTimeOffset Shift(DateTimeOffset t) => t > pausedAt ? t + delta : t;
        DateTimeOffset? ShiftN(DateTimeOffset? t) => t is { } v ? Shift(v) : null;

        s.PhaseEndsAt = ShiftN(s.PhaseEndsAt);
        s.Quiz.HardRevealAt = ShiftN(s.Quiz.HardRevealAt);
        s.Quiz.StepEndsAt = ShiftN(s.Quiz.StepEndsAt);
        if (s.Quiz.Current is { Ended: false } round)
        {
            round.UnlockAt = Shift(round.UnlockAt);
            round.EndsAt = Shift(round.EndsAt);
        }

        foreach (var p in s.Players)
        {
            p.LockedUntil = ShiftN(p.LockedUntil);
            p.NextProbeAt = ShiftN(p.NextProbeAt);
        }

        foreach (var p in s.Probes.Open)
            p.ExpiresAt = Shift(p.ExpiresAt);
        foreach (var p in s.Probes.Pending)
            p.DueAt = Shift(p.DueAt);
        s.Probes.NextScanAt = ShiftN(s.Probes.NextScanAt);
        foreach (var a in s.Asks)
            a.ExpiresAt = Shift(a.ExpiresAt);
        foreach (var c in s.Chests)
            c.ExpiresAt = Shift(c.ExpiresAt);
        s.Emoji.FlushAt = ShiftN(s.Emoji.FlushAt);
    }
}
