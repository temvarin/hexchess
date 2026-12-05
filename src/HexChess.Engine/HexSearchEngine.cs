using System.Collections.Immutable;
using HexChess.Domain;

namespace HexChess.Engine;

/// <summary>
/// Deep client-side Negamax + Alpha-Beta + Quiescence search engine for Gliński's Hexagonal Chess.
/// Cooperative yielding between root moves keeps the Blazor WebAssembly UI thread responsive.
/// </summary>
public sealed class HexSearchEngine
{
    private const int MateScore = 50_000;
    private const int GlinskiStalematePenalty = -500; // Official Gliński ¾–¼ favors the stalemating side.
    private const int TranspositionTableSize = 1 << 16; // 65,536 entries (~1.5 MB).
    private const int TranspositionMask = TranspositionTableSize - 1;
    private const int MaxPseudoMovesPerNode = 256;
    private const int MaxSearchPlies = 16;

    private readonly TimeProvider _timeProvider;
    private readonly Random _random;
    private readonly TranspositionEntry[] _tt = new TranspositionEntry[TranspositionTableSize];

    private enum BoundKind : byte
    {
        Exact = 0,
        Lower = 1,
        Upper = 2
    }

    private struct TranspositionEntry
    {
        public ulong Key;
        public int Depth;
        public int Score;
        public BoundKind Bound;
        public Move BestMove;
        public bool Occupied;
    }

    /// <summary>
    /// Initializes the search engine with deterministic clock and randomness dependencies.
    /// </summary>
    public HexSearchEngine(TimeProvider timeProvider, Random random)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _random = random ?? throw new ArgumentNullException(nameof(random));
    }

    /// <summary>
    /// Searches for the strongest legal move in <paramref name="state"/> within the requested preset.
    /// </summary>
    public async Task<SearchResult> ChooseMoveAsync(
        GameState state,
        AiDifficulty difficulty,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);

        ImmutableArray<Move> rootMoves = state.GetLegalMoves();
        if (rootMoves.IsEmpty)
        {
            throw new InvalidOperationException("Cannot choose a move when the game has already ended.");
        }

        if (rootMoves.Length == 1)
        {
            return new SearchResult(rootMoves[0], 0, 1, 1);
        }

        (int maxDepth, TimeSpan timeBudget, long maxNodes) = difficulty switch
        {
            AiDifficulty.Casual => (2, TimeSpan.FromMilliseconds(250), 25_000L),
            AiDifficulty.Club => (3, TimeSpan.FromMilliseconds(550), 80_000L),
            AiDifficulty.Tactical => (4, TimeSpan.FromMilliseconds(1200), 250_000L),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        SearchContext context = new(
            new SearchBoard(state),
            _timeProvider,
            _timeProvider.GetTimestamp(),
            timeBudget,
            maxNodes,
            cancellationToken);

        Move bestMove = rootMoves[0];
        int bestEval = 0;
        int depthReached = 0;
        List<(Move Move, int Score)> rootScores = new(rootMoves.Length);

        for (int depth = 1; depth <= maxDepth; depth++)
        {
            if (depth > 1 && context.IsStopped())
            {
                break;
            }

            List<(Move Move, int Score)> currentScores = new(rootMoves.Length);
            Move iterBest = bestMove;
            int iterAlpha = -MateScore * 2;
            int iterBeta = MateScore * 2;
            bool aborted = false;

            Move[] orderedRoot = OrderRootMoves(context.Board, rootMoves, depth > 1 ? bestMove : null);
            foreach (Move move in orderedRoot)
            {
                // Yield once per root move so the Blazor WebAssembly UI stays interactive without inner-node Task allocations.
                await Task.Yield();

                SearchBoard.UndoState undo = context.Board.MakeMove(move);
                int score = -Negamax(context, depth - 1, 1, -iterBeta, -iterAlpha);
                context.Board.UnmakeMove(in undo);

                if (context.Aborted)
                {
                    aborted = true;
                    break;
                }

                currentScores.Add((move, score));
                if (score > iterAlpha)
                {
                    iterAlpha = score;
                    iterBest = move;
                }
            }

            if (!aborted && currentScores.Count > 0)
            {
                bestMove = iterBest;
                bestEval = iterAlpha;
                depthReached = depth;
                rootScores = currentScores;
            }
            else
            {
                break;
            }
        }

        if (difficulty == AiDifficulty.Casual && rootScores.Count > 1)
        {
            bestMove = PickCasualMove(rootScores, bestEval, bestMove);
        }

        return new SearchResult(bestMove, bestEval, depthReached, context.Nodes);
    }

    private int Negamax(
        SearchContext ctx,
        int depth,
        int plyFromRoot,
        int alpha,
        int beta)
    {
        if ((ctx.Nodes & 2047) == 0 && ctx.IsStopped())
        {
            ctx.Aborted = true;
            return 0;
        }

        ctx.Nodes++;

        int origAlpha = alpha;
        int ttIndex = (int)(ctx.Board.Hash & TranspositionMask);
        TranspositionEntry ttEntry = _tt[ttIndex];
        Move? ttMove = null;
        if (ttEntry.Occupied && ttEntry.Key == ctx.Board.Hash)
        {
            ttMove = ttEntry.BestMove;
            if (ttEntry.Depth >= depth)
            {
                int ttScore = DecodeScore(ttEntry.Score, plyFromRoot);
                switch (ttEntry.Bound)
                {
                    case BoundKind.Exact:
                        return ttScore;
                    case BoundKind.Lower:
                        if (ttScore > alpha)
                        {
                            alpha = ttScore;
                        }

                        break;
                    case BoundKind.Upper:
                        if (ttScore < beta)
                        {
                            beta = ttScore;
                        }

                        break;
                }

                if (alpha >= beta)
                {
                    return ttScore;
                }
            }
        }

        if (depth <= 0 || plyFromRoot >= MaxSearchPlies - 1)
        {
            return Quiescence(ctx, alpha, beta, 0);
        }

        Move[] moves = ctx.GetMoveBuffer(plyFromRoot);
        int moveCount = ctx.Board.GeneratePseudoLegalMoves(moves, capturesOnly: false);
        SortMoves(ctx.Board, moves.AsSpan(0, moveCount), ttMove);

        int legalCount = 0;
        int bestScore = -MateScore * 2;
        Move bestLocalMove = default;
        PieceColor moverColor = ctx.Board.SideToMove;

        for (int i = 0; i < moveCount; i++)
        {
            Move candidate = moves[i];
            SearchBoard.UndoState undo = ctx.Board.MakeMove(candidate);
            if (ctx.Board.IsKingInCheck(moverColor))
            {
                ctx.Board.UnmakeMove(in undo);
                continue;
            }

            legalCount++;
            int score = -Negamax(ctx, depth - 1, plyFromRoot + 1, -beta, -alpha);
            ctx.Board.UnmakeMove(in undo);

            if (ctx.Aborted)
            {
                return 0;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestLocalMove = candidate;
            }

            if (score > alpha)
            {
                alpha = score;
            }

            if (alpha >= beta)
            {
                break;
            }
        }

        if (legalCount == 0)
        {
            return ctx.Board.IsKingInCheck(moverColor)
                ? -MateScore + plyFromRoot
                : GlinskiStalematePenalty;
        }

        BoundKind bound = bestScore <= origAlpha
            ? BoundKind.Upper
            : (bestScore >= beta ? BoundKind.Lower : BoundKind.Exact);

        _tt[ttIndex] = new TranspositionEntry
        {
            Key = ctx.Board.Hash,
            Depth = depth,
            Score = EncodeScore(bestScore, plyFromRoot),
            Bound = bound,
            BestMove = bestLocalMove,
            Occupied = true
        };

        return bestScore;
    }

    private static int Quiescence(SearchContext ctx, int alpha, int beta, int qDepth)
    {
        ctx.Nodes++;
        int standPat = PositionEvaluator.Evaluate(ctx.Board);
        if (standPat >= beta || qDepth >= 4)
        {
            return standPat;
        }

        if (standPat > alpha)
        {
            alpha = standPat;
        }

        Move[] captures = ctx.GetQuiescenceBuffer(qDepth);
        int capCount = ctx.Board.GeneratePseudoLegalMoves(captures, capturesOnly: true);
        SortMoves(ctx.Board, captures.AsSpan(0, capCount), null);

        PieceColor moverColor = ctx.Board.SideToMove;
        for (int i = 0; i < capCount; i++)
        {
            Move capture = captures[i];
            SearchBoard.UndoState undo = ctx.Board.MakeMove(capture);
            if (ctx.Board.IsKingInCheck(moverColor))
            {
                ctx.Board.UnmakeMove(in undo);
                continue;
            }

            int score = -Quiescence(ctx, -beta, -alpha, qDepth + 1);
            ctx.Board.UnmakeMove(in undo);

            if (score >= beta)
            {
                return score;
            }

            if (score > alpha)
            {
                alpha = score;
            }
        }

        return alpha;
    }

    private static Move[] OrderRootMoves(SearchBoard board, ImmutableArray<Move> rootMoves, Move? pvMove)
    {
        Move[] ordered = [.. rootMoves];
        SortMoves(board, ordered, pvMove);
        return ordered;
    }

    private static void SortMoves(SearchBoard board, Span<Move> moves, Move? ttMove)
    {
        if (moves.Length <= 1)
        {
            return;
        }

        Span<int> scores = stackalloc int[moves.Length];
        for (int i = 0; i < moves.Length; i++)
        {
            scores[i] = ScoreMoveOrdering(board, moves[i], ttMove);
        }

        for (int i = 1; i < moves.Length; i++)
        {
            Move keyMove = moves[i];
            int keyScore = scores[i];
            int j = i - 1;
            while (j >= 0 && scores[j] < keyScore)
            {
                moves[j + 1] = moves[j];
                scores[j + 1] = scores[j];
                j--;
            }

            moves[j + 1] = keyMove;
            scores[j + 1] = keyScore;
        }
    }

    private static int ScoreMoveOrdering(SearchBoard board, Move move, Move? ttMove)
    {
        if (ttMove is Move pv && move == pv)
        {
            return 1_000_000;
        }

        int score = 0;
        if (board.Cells[move.To.Index] is Piece victim)
        {
            Piece attacker = board.Cells[move.From.Index]!.Value;
            score += 10_000 + (PositionEvaluator.PieceValue(victim.Kind) * 10) - PositionEvaluator.PieceValue(attacker.Kind);
        }
        else if (board.EnPassantTarget is Hex ep && move.To == ep &&
                 board.Cells[move.From.Index] is Piece p && p.Kind == PieceKind.Pawn)
        {
            score += 10_900;
        }

        if (move.Promotion is PieceKind promo)
        {
            score += 8_000 + PositionEvaluator.PieceValue(promo);
        }

        return score;
    }

    private Move PickCasualMove(List<(Move Move, int Score)> scoredMoves, int bestScore, Move fallback)
    {
        const int toleranceCp = 65;
        List<Move> pool = [];
        foreach ((Move move, int score) in scoredMoves)
        {
            if (score >= bestScore - toleranceCp)
            {
                pool.Add(move);
            }
        }

        return pool.Count > 0 ? pool[_random.Next(pool.Count)] : fallback;
    }

    private static int EncodeScore(int score, int ply) =>
        score > MateScore - 500 ? score + ply : (score < -MateScore + 500 ? score - ply : score);

    private static int DecodeScore(int score, int ply) =>
        score > MateScore - 500 ? score - ply : (score < -MateScore + 500 ? score + ply : score);

    private sealed class SearchContext
    {
        private readonly TimeProvider _timeProvider;
        private readonly long _startTimestamp;
        private readonly TimeSpan _budget;
        private readonly long _maxNodes;
        private readonly CancellationToken _cancellationToken;
        private readonly Move[][] _moveBuffers;
        private readonly Move[][] _qBuffers;

        public SearchContext(
            SearchBoard board,
            TimeProvider timeProvider,
            long startTimestamp,
            TimeSpan budget,
            long maxNodes,
            CancellationToken cancellationToken)
        {
            Board = board;
            _timeProvider = timeProvider;
            _startTimestamp = startTimestamp;
            _budget = budget;
            _maxNodes = maxNodes;
            _cancellationToken = cancellationToken;
            _moveBuffers = new Move[MaxSearchPlies][];
            for (int i = 0; i < MaxSearchPlies; i++)
            {
                _moveBuffers[i] = new Move[MaxPseudoMovesPerNode];
            }

            _qBuffers = new Move[5][];
            for (int i = 0; i < _qBuffers.Length; i++)
            {
                _qBuffers[i] = new Move[128];
            }
        }

        public SearchBoard Board { get; }
        public long Nodes { get; set; }
        public bool Aborted { get; set; }

        public Move[] GetMoveBuffer(int ply) => _moveBuffers[ply];
        public Move[] GetQuiescenceBuffer(int qDepth) => _qBuffers[qDepth];

        public bool IsStopped() =>
            _cancellationToken.IsCancellationRequested ||
            Nodes >= _maxNodes ||
            _timeProvider.GetElapsedTime(_startTimestamp) >= _budget;
    }
}
