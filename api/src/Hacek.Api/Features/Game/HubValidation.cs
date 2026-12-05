// Owner: rooms-hub. Shape checks done in the hub BEFORE a command is sent (rules in the room are separate).

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game;

public static class HubValidation
{
    public const int MaxIdLength = 64;
    public const int MaxTokenLength = 64;
    public const int MaxWorlds = 6;
    public const int MaxSwipeMarks = 10;

    /// <summary>Ids from clients (roundId, probeId, askId, chestId, playerId, cardId, zone/option/item ids):
    /// non-empty, ≤ 64 chars, [A-Za-z0-9_-] only.</summary>
    public static bool IsId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength)
            return false;
        foreach (var c in id)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
                return false;
        }
        return true;
    }

    /// <summary>Distinct, defined enum values, ≤ 6.</summary>
    public static bool IsWorldSet(IReadOnlyList<World>? worlds)
    {
        if (worlds is null || worlds.Count > MaxWorlds)
            return false;
        var seen = new HashSet<World>();
        foreach (var world in worlds)
        {
            if (!Enum.IsDefined(world) || !seen.Add(world))
                return false;
        }
        return true;
    }

    /// <summary>Non-null; ids valid; bet percent 0..100; swipe marks non-empty, ≤ 10, distinct cardIds.</summary>
    public static bool IsAnswer(Answer? answer) => answer switch
    {
        TapAnswer a => IsId(a.ZoneId),
        OptionAnswer a => IsId(a.OptionId),
        StopAnswer a => IsId(a.ItemId),
        BetAnswer a => IsId(a.OptionId) && a.Percent is >= 0 and <= 100,
        SwipeAnswer a => IsSwipe(a.Marks),
        _ => false,
    };

    public static bool IsSlot(int slot) => slot is >= 0 and <= 2;

    /// <summary>Skin/animal with a well-formed id, or photo. Whether the id exists in avatars.json is a room rule.</summary>
    public static bool IsAvatarChoice(AvatarChoice? choice) => choice switch
    {
        SkinChoice c => IsId(c.Id),
        AnimalChoice c => IsId(c.Id),
        PhotoChoice => true,
        _ => false,
    };

    /// <summary>A defined value of <typeparamref name="T"/> (the JSON binder is strict; this guards direct calls).</summary>
    public static bool IsDefined<T>(T value) where T : struct, Enum => Enum.IsDefined(value);

    /// <summary>Client session ids are UUIDs.</summary>
    public static bool IsSessionId(string? sessionId) => RoomTokens.IsValidSessionId(sessionId);

    /// <summary>JoinRequest.teacherToken: null (a student) or at most 64 chars (whether it matches is a room rule).</summary>
    public static bool IsOptionalToken(string? token) => token is null || token.Length <= MaxTokenLength;

    /// <summary>HostJoin hostToken: present and at most 64 chars (whether it matches is a room rule → 'badToken').</summary>
    public static bool IsToken(string? token) => token is not null && token.Length <= MaxTokenLength;

    /// <summary>The code upper-cased if it then matches ^[A-HJ-NP-Z2-9]{6}$, else null (→ 'roomNotFound' / 404).</summary>
    public static string? NormalizeCode(string? code)
    {
        if (code is null || code.Length != RoomTokens.CodeLength)
            return null;
        var upper = code.ToUpperInvariant();
        return RoomTokens.IsValidCode(upper) ? upper : null;
    }

    private static bool IsSwipe(IReadOnlyList<SwipeMark>? marks)
    {
        if (marks is null || marks.Count is 0 or > MaxSwipeMarks)
            return false;
        var cards = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mark in marks)
        {
            if (mark is null || !IsId(mark.CardId) || !cards.Add(mark.CardId))
                return false;
        }
        return true;
    }
}
