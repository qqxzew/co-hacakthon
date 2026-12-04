// REST contract (openapi.yaml): rooms.

using System.ComponentModel.DataAnnotations;
using Hacek.Api.Infrastructure.Contracts;

namespace Hacek.Api.Features.Rooms;

/// <summary>POST /api/rooms body. Grade is 7, 8 or 9; quizMinutes 10..25 (both → 400 invalid);
/// dpaAccepted must be true (→ 400 dpaRequired, checked by the endpoint).</summary>
public sealed record CreateRoom(
    [property: Range(7, 9)] int Grade,
    [property: Range(10, 25)] int QuizMinutes,
    bool TrapsEnabled,
    bool Sound,
    bool DpaAccepted);

/// <summary>Tokens: 128-bit random, base64url without padding (22 chars).</summary>
public sealed record RoomCreated(string Code, string HostToken, string TeacherToken, string JoinUrl);

public sealed record RoomInfo(string Code, Phase Phase, int PlayerCount, bool AcceptingPlayers);
