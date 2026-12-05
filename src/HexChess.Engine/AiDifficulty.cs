using HexChess.Domain;

namespace HexChess.Engine;

/// <summary>
/// Opponent strength presets for the client-side WebAssembly search engine.
/// </summary>
public enum AiDifficulty
{
    /// <summary>Shallow 2-ply search with occasional human-like inaccuracies.</summary>
    Casual = 0,

    /// <summary>Balanced 3-ply alpha-beta search with quiescence capture resolution.</summary>
    Club = 1,

    /// <summary>Iterative-deepening search (up to 5 plies) with transposition table and 1.2s budget.</summary>
    Tactical = 2
}

/// <summary>
/// Result returned by <see cref="HexSearchEngine.ChooseMoveAsync"/>.
/// </summary>
/// <param name="BestMove">Selected legal move.</param>
/// <param name="EvaluationCp">Estimated centipawn score from the side-to-move perspective.</param>
/// <param name="DepthReached">Maximum full-width search depth completed.</param>
/// <param name="NodesSearched">Total search and quiescence nodes evaluated.</param>
public sealed record SearchResult(
    Move BestMove,
    int EvaluationCp,
    int DepthReached,
    long NodesSearched);
