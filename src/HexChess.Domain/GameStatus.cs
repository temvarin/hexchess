namespace HexChess.Domain;

/// <summary>
/// Current lifecycle status of a hexagonal chess game.
/// </summary>
public enum GameStatus
{
    /// <summary>Game is ongoing without check.</summary>
    InProgress = 0,

    /// <summary>Game is ongoing and the side to move is in check.</summary>
    Check = 1,

    /// <summary>Side to move is in check with zero legal moves.</summary>
    Checkmate = 2,

    /// <summary>
    /// Side to move is not in check and has zero legal moves.
    /// In official Gliński rules this awards 0.75 points to the delivering side and 0.25 to the stalemated side.
    /// </summary>
    Stalemate = 3,

    /// <summary>Same position repeated three times with identical side to move and en-passant rights.</summary>
    DrawByRepetition = 4,

    /// <summary>100 half-moves elapsed without a pawn move or capture.</summary>
    DrawByFiftyMoveRule = 5,

    /// <summary>Remaining material cannot deliver checkmate.</summary>
    DrawByInsufficientMaterial = 6,

    /// <summary>A player resigned.</summary>
    Resigned = 7,

    /// <summary>Both players agreed to a draw.</summary>
    AgreedDraw = 8
}

/// <summary>
/// Outcome and Gliński-accurate match points for a game state.
/// </summary>
/// <param name="Status">Current game status.</param>
/// <param name="Winner">Winner or stalemate-delivering side where applicable.</param>
/// <param name="WhiteScore">Match points for White (<c>1.0</c>, <c>0.75</c>, <c>0.5</c>, <c>0.25</c>, or <c>0.0</c>).</param>
/// <param name="BlackScore">Match points for Black (<c>1.0</c>, <c>0.75</c>, <c>0.5</c>, <c>0.25</c>, or <c>0.0</c>).</param>
public readonly record struct GameResult(
    GameStatus Status,
    PieceColor? Winner,
    decimal WhiteScore,
    decimal BlackScore)
{
    /// <summary>Whether the game has ended.</summary>
    public bool IsGameOver => Status is not GameStatus.InProgress and not GameStatus.Check;

    /// <summary>Human-readable score string using Gliński's ¾–¼ stalemate fractions.</summary>
    public string ScoreLabel => (Status, Winner) switch
    {
        (GameStatus.InProgress or GameStatus.Check, _) => "*",
        (GameStatus.Stalemate, PieceColor.White) => "¾–¼",
        (GameStatus.Stalemate, PieceColor.Black) => "¼–¾",
        (_, PieceColor.White) => "1–0",
        (_, PieceColor.Black) => "0–1",
        _ => "½–½"
    };

    /// <summary>Creates an active non-terminal result.</summary>
    public static GameResult Active(bool inCheck) =>
        new(inCheck ? GameStatus.Check : GameStatus.InProgress, null, 0m, 0m);

    /// <summary>Creates a decisive win result (checkmate or resignation).</summary>
    public static GameResult Win(GameStatus status, PieceColor winner) =>
        winner == PieceColor.White
            ? new(status, PieceColor.White, 1m, 0m)
            : new(status, PieceColor.Black, 0m, 1m);

    /// <summary>Creates an official Gliński ¾–¼ stalemate result.</summary>
    public static GameResult GlinskiStalemate(PieceColor deliveringSide) =>
        deliveringSide == PieceColor.White
            ? new(GameStatus.Stalemate, PieceColor.White, 0.75m, 0.25m)
            : new(GameStatus.Stalemate, PieceColor.Black, 0.25m, 0.75m);

    /// <summary>Creates a ½–½ draw result.</summary>
    public static GameResult Draw(GameStatus status) =>
        new(status, null, 0.5m, 0.5m);
}
