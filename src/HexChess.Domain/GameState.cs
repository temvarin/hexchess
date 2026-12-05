using System.Collections.Immutable;

namespace HexChess.Domain;

/// <summary>
/// Immutable, self-validating Gliński's Hexagonal Chess game state.
/// All moves, checks, checkmates, ¾–¼ stalemates, repetitions, and 50-move draws are computed deterministically.
/// </summary>
public sealed class GameState
{
    private readonly ImmutableArray<Piece?> _board;
    private readonly ImmutableArray<Move> _legalMoves;
    private readonly ImmutableDictionary<ulong, int> _repetitionCounts;

    private GameState(
        ImmutableArray<Piece?> board,
        PieceColor sideToMove,
        Hex? enPassantTarget,
        Hex? enPassantCapturedPawn,
        int halfMoveClock,
        int ply,
        ulong positionHash,
        ImmutableDictionary<ulong, int> repetitionCounts,
        ImmutableArray<MoveRecord> history,
        GameResult result,
        ImmutableArray<Move> legalMoves)
    {
        _board = board;
        SideToMove = sideToMove;
        EnPassantTarget = enPassantTarget;
        EnPassantCapturedPawn = enPassantCapturedPawn;
        HalfMoveClock = halfMoveClock;
        Ply = ply;
        PositionHash = positionHash;
        _repetitionCounts = repetitionCounts;
        History = history;
        Result = result;
        _legalMoves = legalMoves;
    }

    /// <summary>Current board occupancy indexed by <see cref="Hex.Index"/> (length 91).</summary>
    public ReadOnlySpan<Piece?> BoardSpan => _board.AsSpan();

    /// <summary>Player whose turn it is to move.</summary>
    public PieceColor SideToMove { get; }

    /// <summary>Empty cell crossed by a pawn double-step on the previous ply, if en passant is possible.</summary>
    public Hex? EnPassantTarget { get; }

    /// <summary>Cell holding the pawn vulnerable to en-passant capture on this ply.</summary>
    public Hex? EnPassantCapturedPawn { get; }

    /// <summary>Plies elapsed since the last pawn push or capture (100 triggers 50-move draw).</summary>
    public int HalfMoveClock { get; }

    /// <summary>Total half-moves played so far.</summary>
    public int Ply { get; }

    /// <summary>64-bit Zobrist hash of the current position.</summary>
    public ulong PositionHash { get; }

    /// <summary>Ordered move history from ply 0 to <see cref="Ply"/>.</summary>
    public ImmutableArray<MoveRecord> History { get; }

    /// <summary>Current status and Gliński score of the game.</summary>
    public GameResult Result { get; }

    /// <summary>Indexed board lookup helper.</summary>
    public Piece? this[Hex hex] => _board[hex.Index];

    /// <summary>Creates the standard starting position for Gliński's Hexagonal Chess.</summary>
    public static GameState CreateInitial() =>
        FromBoard(GlinskiSetup.CreateInitialBoard(), PieceColor.White);

    /// <summary>Creates a <see cref="GameState"/> from an explicit board array (useful for tactical tests and rules sandbox).</summary>
    public static GameState FromBoard(
        ImmutableArray<Piece?> board,
        PieceColor sideToMove,
        Hex? enPassantTarget = null,
        Hex? enPassantCapturedPawn = null,
        int halfMoveClock = 0,
        int ply = 0)
    {
        if (board.Length != Hex.CellCount)
        {
            throw new ArgumentException($"Board must contain exactly {Hex.CellCount} cells.", nameof(board));
        }

        ulong hash = ZobristHash.Compute(board.AsSpan(), sideToMove, enPassantTarget);
        ImmutableDictionary<ulong, int> reps = ImmutableDictionary<ulong, int>.Empty.Add(hash, 1);
        ImmutableArray<Move> legalMoves = MoveGenerator.GetLegalMoves(board.AsSpan(), sideToMove, enPassantTarget, enPassantCapturedPawn);
        GameResult result = EvaluateResult(board.AsSpan(), sideToMove, legalMoves, halfMoveClock, reps, hash);

        return new GameState(
            board,
            sideToMove,
            enPassantTarget,
            enPassantCapturedPawn,
            halfMoveClock,
            ply,
            hash,
            reps,
            [],
            result,
            result.IsGameOver ? [] : legalMoves);
    }

    /// <summary>Replays a sequence of moves from the initial Gliński setup.</summary>
    public static GameState FromMoves(IEnumerable<Move> moves)
    {
        ArgumentNullException.ThrowIfNull(moves);
        GameState state = CreateInitial();
        foreach (Move move in moves)
        {
            state = state.ApplyMove(move);
        }

        return state;
    }

    /// <summary>
    /// Computes legal movement targets for a single showcased piece on a sandbox board without triggering draw rules.
    /// </summary>
    public static ImmutableArray<Move> GetPreviewMoves(ImmutableArray<Piece?> board, Hex origin)
    {
        if (board.Length != Hex.CellCount)
        {
            throw new ArgumentException($"Board must contain exactly {Hex.CellCount} cells.", nameof(board));
        }

        if (board[origin.Index] is not Piece piece)
        {
            return [];
        }

        return MoveGenerator.GetLegalMovesFrom(board.AsSpan(), origin, piece.Color, null, null);
    }

    /// <summary>Returns all legal moves available in this position (empty if the game has ended).</summary>
    public ImmutableArray<Move> GetLegalMoves() => _legalMoves;

    /// <summary>Returns all legal moves originating at <paramref name="origin"/>.</summary>
    public ImmutableArray<Move> GetLegalMovesFrom(Hex origin)
    {
        if (Result.IsGameOver)
        {
            return [];
        }

        List<Move> filtered = [];
        foreach (Move move in _legalMoves)
        {
            if (move.From == origin)
            {
                filtered.Add(move);
            }
        }

        return [.. filtered];
    }

    /// <summary>Checks whether <paramref name="move"/> is strictly legal in the current state.</summary>
    public bool IsLegalMove(Move move) => _legalMoves.Contains(move);

    /// <summary>Attempts to apply <paramref name="move"/>, returning <see langword="false"/> if illegal or already terminal.</summary>
    public bool TryApplyMove(Move move, out GameState next)
    {
        if (Result.IsGameOver || !IsLegalMove(move))
        {
            next = this;
            return false;
        }

        Piece movingPiece = _board[move.From.Index]!.Value;
        bool isEnPassant = movingPiece.Kind == PieceKind.Pawn &&
            EnPassantTarget is Hex ep &&
            move.To == ep &&
            EnPassantCapturedPawn.HasValue;

        Piece? capturedPiece = isEnPassant
            ? _board[EnPassantCapturedPawn!.Value.Index]
            : _board[move.To.Index];

        Piece?[] nextBoardArray = _board.ToArray();
        nextBoardArray[move.From.Index] = null;
        if (isEnPassant)
        {
            nextBoardArray[EnPassantCapturedPawn!.Value.Index] = null;
        }

        Piece placedPiece = move.Promotion.HasValue
            ? new Piece(SideToMove, move.Promotion.Value)
            : movingPiece;
        nextBoardArray[move.To.Index] = placedPiece;

        Hex? nextEpTarget = null;
        Hex? nextEpCaptured = null;
        if (movingPiece.Kind == PieceKind.Pawn && Hex.Distance(move.From, move.To) == 2)
        {
            move.From.TryStep(Hex.ForwardDirection(SideToMove), out Hex skipped);
            nextEpTarget = skipped;
            nextEpCaptured = move.To;
        }

        int nextHalfMoveClock = movingPiece.Kind == PieceKind.Pawn || capturedPiece.HasValue
            ? 0
            : HalfMoveClock + 1;

        PieceColor nextTurn = SideToMove.Opponent();
        ImmutableArray<Piece?> nextBoard = [.. nextBoardArray];
        ulong nextHash = ZobristHash.Compute(nextBoard.AsSpan(), nextTurn, nextEpTarget);
        int nextRepCount = _repetitionCounts.TryGetValue(nextHash, out int existing) ? existing + 1 : 1;
        ImmutableDictionary<ulong, int> nextReps = _repetitionCounts.SetItem(nextHash, nextRepCount);

        ImmutableArray<Move> nextLegal = MoveGenerator.GetLegalMoves(
            nextBoard.AsSpan(), nextTurn, nextEpTarget, nextEpCaptured);
        GameResult nextResult = EvaluateResult(
            nextBoard.AsSpan(), nextTurn, nextLegal, nextHalfMoveClock, nextReps, nextHash);

        bool inCheck = nextResult.Status is GameStatus.Check or GameStatus.Checkmate;
        bool isCheckmate = nextResult.Status == GameStatus.Checkmate;
        bool isStalemate = nextResult.Status == GameStatus.Stalemate;

        (string algebraic, bool disambFile, bool disambRank) = GlinskiNotation.Format(
            _board.AsSpan(),
            _legalMoves,
            move,
            movingPiece,
            capturedPiece.HasValue,
            isEnPassant,
            inCheck,
            isCheckmate);

        MoveRecord record = new(
            move,
            movingPiece,
            capturedPiece,
            isEnPassant,
            inCheck,
            isCheckmate,
            isStalemate,
            algebraic,
            disambFile,
            disambRank);

        next = new GameState(
            nextBoard,
            nextTurn,
            nextEpTarget,
            nextEpCaptured,
            nextHalfMoveClock,
            Ply + 1,
            nextHash,
            nextReps,
            History.Add(record),
            nextResult,
            nextResult.IsGameOver ? [] : nextLegal);

        return true;
    }

    /// <summary>Applies a legal move or throws <see cref="InvalidOperationException"/> if illegal.</summary>
    public GameState ApplyMove(Move move) =>
        TryApplyMove(move, out GameState next)
            ? next
            : throw new InvalidOperationException($"Illegal move '{move.ToUci()}' in current position (ply {Ply}).");

    /// <summary>Returns whether the current side to move is in check.</summary>
    public bool IsInCheck() => MoveGenerator.IsKingInCheck(_board.AsSpan(), SideToMove);

    /// <summary>Returns the cell of the king belonging to <paramref name="color"/>, if present.</summary>
    public Hex? FindKing(PieceColor color) => MoveGenerator.FindKing(_board.AsSpan(), color);

    private static GameResult EvaluateResult(
        ReadOnlySpan<Piece?> board,
        PieceColor sideToMove,
        ImmutableArray<Move> legalMoves,
        int halfMoveClock,
        ImmutableDictionary<ulong, int> reps,
        ulong hash)
    {
        bool inCheck = MoveGenerator.IsKingInCheck(board, sideToMove);

        if (legalMoves.IsEmpty)
        {
            return inCheck
                ? GameResult.Win(GameStatus.Checkmate, sideToMove.Opponent())
                : GameResult.GlinskiStalemate(sideToMove.Opponent());
        }

        if (reps.TryGetValue(hash, out int count) && count >= 3)
        {
            return GameResult.Draw(GameStatus.DrawByRepetition);
        }

        if (halfMoveClock >= 100)
        {
            return GameResult.Draw(GameStatus.DrawByFiftyMoveRule);
        }

        if (HasInsufficientMaterial(board))
        {
            return GameResult.Draw(GameStatus.DrawByInsufficientMaterial);
        }

        return GameResult.Active(inCheck);
    }

    private static bool HasInsufficientMaterial(ReadOnlySpan<Piece?> board)
    {
        int whiteMinors = 0;
        int blackMinors = 0;

        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (board[i] is not Piece piece || piece.Kind == PieceKind.King)
            {
                continue;
            }

            if (piece.Kind is PieceKind.Pawn or PieceKind.Rook or PieceKind.Queen)
            {
                return false;
            }

            if (piece.Color == PieceColor.White)
            {
                whiteMinors++;
            }
            else
            {
                blackMinors++;
            }

            if (whiteMinors + blackMinors > 1)
            {
                return false;
            }
        }

        return true;
    }
}
