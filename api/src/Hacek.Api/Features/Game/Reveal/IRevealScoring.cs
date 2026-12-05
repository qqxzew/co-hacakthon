// Owner: reveal-report. The three Scorer operations the reveal needs, behind a seam so the builder's tests
// don't depend on the rounds-scoring slice. Production always uses ScorerRevealScoring (= Scorer).

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;

namespace Hacek.Api.Features.Game.Reveal;

public interface IRevealScoring
{
    /// <summary>Scorer.ReturnProbePoints: lost + BonusPerProbe per resisted/verified probe, added to the score.</summary>
    int ReturnProbePoints(PlayerState player, GameOptions options);

    /// <summary>Scorer.Rerank.</summary>
    void Rerank(RoomContext ctx);

    /// <summary>Scorer.Podium (teacher excluded, after returns).</summary>
    IReadOnlyList<LeaderboardEntry> Podium(RoomState state);
}

public sealed class ScorerRevealScoring : IRevealScoring
{
    public static readonly ScorerRevealScoring Instance = new();

    private ScorerRevealScoring() { }

    public int ReturnProbePoints(PlayerState player, GameOptions options) => Scorer.ReturnProbePoints(player, options);

    public void Rerank(RoomContext ctx) => Scorer.Rerank(ctx);

    public IReadOnlyList<LeaderboardEntry> Podium(RoomState state) => Scorer.Podium(state);
}
