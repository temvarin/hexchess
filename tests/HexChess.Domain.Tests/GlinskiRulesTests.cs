namespace HexChess.Domain.Tests;

public sealed class GlinskiRulesTests
{
    [Fact]
    public void Initial_position_has_36_pieces_and_51_legal_opening_moves_for_white()
    {
        GameState state = GameState.CreateInitial();

        int whitePieces = 0;
        int blackPieces = 0;
        foreach (Hex hex in Hex.All)
        {
            if (state[hex] is Piece p)
            {
                if (p.Color == PieceColor.White)
                {
                    whitePieces++;
                }
                else
                {
                    blackPieces++;
                }
            }
        }

        Assert.Equal(18, whitePieces);
        Assert.Equal(18, blackPieces);
        Assert.Equal(51, state.GetLegalMoves().Length);
        Assert.Equal(GameStatus.InProgress, state.Result.Status);
    }

    [Fact]
    public void Pawn_captures_obliquely_across_edges_and_cannot_capture_straight_ahead()
    {
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("g1").Index] = new Piece(PieceColor.White, PieceKind.King);
        board[Hex.Parse("g10").Index] = new Piece(PieceColor.Black, PieceKind.King);
        board[Hex.Parse("f5").Index] = new Piece(PieceColor.White, PieceKind.Pawn);
        board[Hex.Parse("f6").Index] = new Piece(PieceColor.Black, PieceKind.Pawn); // Blocks straight advance
        board[Hex.Parse("e5").Index] = new Piece(PieceColor.Black, PieceKind.Pawn); // Oblique capture target
        board[Hex.Parse("g5").Index] = new Piece(PieceColor.Black, PieceKind.Pawn); // Oblique capture target

        GameState state = GameState.FromBoard([.. board], PieceColor.White);
        var pawnMoves = state.GetLegalMovesFrom(Hex.Parse("f5"));

        Assert.DoesNotContain(pawnMoves, m => m.To == Hex.Parse("f6"));
        Assert.Contains(pawnMoves, m => m.To == Hex.Parse("e5"));
        Assert.Contains(pawnMoves, m => m.To == Hex.Parse("g5"));
        Assert.Equal(2, pawnMoves.Length);
    }

    [Fact]
    public void Pawn_regains_double_step_when_capturing_onto_another_friendly_pawn_start_square()
    {
        // White pawn on d2 captures onto e4 (another White pawn start hex), regaining 2-step to e6.
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("g1").Index] = new Piece(PieceColor.White, PieceKind.King);
        board[Hex.Parse("g10").Index] = new Piece(PieceColor.Black, PieceKind.King);
        board[Hex.Parse("d2").Index] = new Piece(PieceColor.White, PieceKind.Pawn);
        board[Hex.Parse("e4").Index] = new Piece(PieceColor.Black, PieceKind.Knight);

        GameState state = GameState.FromBoard([.. board], PieceColor.White);
        // First advance d2 -> d3 (not a capture yet) — actually from d2 oblique forward-right reaches e3;
        // Let's place White pawn on d3 (1 step behind e4? Wait: d3 -> (-2,3), e4 -> (-1,2) = (-2,3) + (1,-1)!).
        // Let's verify: from d3 (-2,3), oblique capture (+1,-1) lands on (-1,2) = e4!
        board[Hex.Parse("d2").Index] = null;
        board[Hex.Parse("d3").Index] = new Piece(PieceColor.White, PieceKind.Pawn);

        state = GameState.FromBoard([.. board], PieceColor.White);
        state = state.ApplyMove(new Move(Hex.Parse("d3"), Hex.Parse("e4")));
        state = state.ApplyMove(new Move(Hex.Parse("g10"), Hex.Parse("g9")));

        var e4Moves = state.GetLegalMovesFrom(Hex.Parse("e4"));
        Assert.Contains(e4Moves, m => m.To == Hex.Parse("e5"));
        Assert.Contains(e4Moves, m => m.To == Hex.Parse("e6"));
    }

    [Fact]
    public void En_passant_is_allowed_immediately_after_double_step_and_expires_next_turn()
    {
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("g1").Index] = new Piece(PieceColor.White, PieceKind.King);
        board[Hex.Parse("g10").Index] = new Piece(PieceColor.Black, PieceKind.King);
        board[Hex.Parse("f5").Index] = new Piece(PieceColor.White, PieceKind.Pawn);
        board[Hex.Parse("e7").Index] = new Piece(PieceColor.Black, PieceKind.Pawn);

        GameState state = GameState.FromBoard([.. board], PieceColor.White);
        // White double-steps f5 -> f7, passing f6? Wait: f5(0,1) + 2*(0,-1) = f7(0,-1), skipping f6(0,0).
        // Black pawn on e7 (-1,-1): Black oblique capture (+1,0) reaches (0,-1) = f7, while (-1,+1) reaches (-2,0).
        // Wait: e7(-1,-1) captures f6(0,0)? Let's check: (-1,-1) + (1,0) = (0,-1) f7!
        // To capture f6(0,0) en passant, Black pawn needs to stand at e6(-1,0) or g6(1,-1)!
        // Let's verify: e6(-1,0) + (1,0) = (0,0) = f6! Yes!
        board[Hex.Parse("e7").Index] = null;
        board[Hex.Parse("e6").Index] = new Piece(PieceColor.Black, PieceKind.Pawn);

        state = GameState.FromBoard([.. board], PieceColor.White);
        state = state.ApplyMove(new Move(Hex.Parse("f5"), Hex.Parse("f7")));

        var epMove = new Move(Hex.Parse("e6"), Hex.Parse("f6"));
        Assert.True(state.IsLegalMove(epMove));

        GameState afterEp = state.ApplyMove(epMove);
        Assert.Null(afterEp[Hex.Parse("f7")]);
        Assert.Equal(new Piece(PieceColor.Black, PieceKind.Pawn), afterEp[Hex.Parse("f6")]);
        Assert.Contains("e.p.", afterEp.History[^1].Algebraic);

        // If Black ignores en passant, the right expires.
        GameState ignored = state.ApplyMove(new Move(Hex.Parse("g10"), Hex.Parse("g9")));
        ignored = ignored.ApplyMove(new Move(Hex.Parse("g1"), Hex.Parse("g2")));
        Assert.False(ignored.IsLegalMove(epMove));
    }

    [Fact]
    public void Pawn_reaching_opposite_edge_must_promote_to_one_of_four_pieces()
    {
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("g1").Index] = new Piece(PieceColor.White, PieceKind.King);
        board[Hex.Parse("a6").Index] = new Piece(PieceColor.Black, PieceKind.King);
        board[Hex.Parse("f10").Index] = new Piece(PieceColor.White, PieceKind.Pawn);

        GameState state = GameState.FromBoard([.. board], PieceColor.White);
        var promoMoves = state.GetLegalMovesFrom(Hex.Parse("f10"));

        Assert.Equal(4, promoMoves.Length);
        Assert.All(promoMoves, m => Assert.True(m.Promotion.HasValue));
        Assert.False(state.IsLegalMove(new Move(Hex.Parse("f10"), Hex.Parse("f11"))));

        GameState promoted = state.ApplyMove(new Move(Hex.Parse("f10"), Hex.Parse("f11"), PieceKind.Queen));
        Assert.Equal(new Piece(PieceColor.White, PieceKind.Queen), promoted[Hex.Parse("f11")]);
        Assert.Contains("=Q", promoted.History[^1].Algebraic);
    }

    [Fact]
    public void Stalemate_awards_official_glinski_three_quarters_to_delivering_side()
    {
        // Black King trapped in corner a6 (-5, 0): neighbors are a5 (-5,1), b6 (-4,0), b7 (-4,-1), and diagonals.
        // Put White King on c5 (-3, 2) and White Queen on c7 (-3, -1)? Let's verify a clean stalemate corner:
        // Corner l6 (5, -5): neighbors in board are l5 (5,-4), k6 (4,-5), k5 (4,-4).
        // Diagonals from l6 (5,-5): (4,-3) k4? Wait: (5,-5) + (-1,2) = (4,-3) k4; (5,-5) + (-2,1) = (3,-4) i7; (5,-5) + (-1,1) = (4,-4) k5.
        // White Queen at i4 (3, -1) + White Rook at h5 (2, 0)? Let's place White Queen on i5 (3,-2) + White King on k3 (4,-2):
        // Wait: test directly and verify exact check/no-legal-move condition!
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("l6").Index] = new Piece(PieceColor.Black, PieceKind.King);
        board[Hex.Parse("k4").Index] = new Piece(PieceColor.White, PieceKind.King);
        board[Hex.Parse("k5").Index] = new Piece(PieceColor.White, PieceKind.Rook);
        board[Hex.Parse("h6").Index] = new Piece(PieceColor.White, PieceKind.Rook);

        GameState before = GameState.FromBoard([.. board], PieceColor.White);
        GameState after = before.ApplyMove(new Move(Hex.Parse("h6"), Hex.Parse("h7")));

        Assert.Equal(GameStatus.Stalemate, after.Result.Status);
        Assert.Equal(PieceColor.White, after.Result.Winner);
        Assert.Equal(0.75m, after.Result.WhiteScore);
        Assert.Equal(0.25m, after.Result.BlackScore);
        Assert.Equal("¾–¼", after.Result.ScoreLabel);
    }

    [Fact]
    public void Threefold_repetition_and_insufficient_material_end_game_in_draw()
    {
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("g1").Index] = new Piece(PieceColor.White, PieceKind.King);
        board[Hex.Parse("g10").Index] = new Piece(PieceColor.Black, PieceKind.King);
        board[Hex.Parse("f2").Index] = new Piece(PieceColor.White, PieceKind.Bishop);

        GameState insufficient = GameState.FromBoard([.. board], PieceColor.White);
        Assert.Equal(GameStatus.DrawByInsufficientMaterial, insufficient.Result.Status);
        Assert.Equal("½–½", insufficient.Result.ScoreLabel);

        // Add a Rook so material is sufficient, then repeat 3 times.
        board[Hex.Parse("f2").Index] = null;
        board[Hex.Parse("a1").Index] = new Piece(PieceColor.White, PieceKind.Rook);
        GameState state = GameState.FromBoard([.. board], PieceColor.White);

        Move w1 = new(Hex.Parse("g1"), Hex.Parse("g2"));
        Move w2 = new(Hex.Parse("g2"), Hex.Parse("g1"));
        Move b1 = new(Hex.Parse("g10"), Hex.Parse("g9"));
        Move b2 = new(Hex.Parse("g9"), Hex.Parse("g10"));

        state = state.ApplyMove(w1).ApplyMove(b1).ApplyMove(w2).ApplyMove(b2);
        Assert.Equal(GameStatus.InProgress, state.Result.Status);

        state = state.ApplyMove(w1).ApplyMove(b1).ApplyMove(w2).ApplyMove(b2);
        Assert.Equal(GameStatus.DrawByRepetition, state.Result.Status);
    }
}
