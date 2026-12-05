using HexChess.Engine;
using Microsoft.Extensions.Time.Testing;

namespace HexChess.Domain.Tests;

public sealed class EngineTests
{
    [Fact]
    public async Task Engine_finds_forced_mate_in_one_and_returns_legal_move()
    {
        // Black King trapped on l6 (5,-5). White Rook on k4 (4,-3) guards k5/k6/l5/i7?
        // Let's build an unambiguous Rook ladder mate:
        // Black King on f11 (0,-5); White King on f8 (0,-2); White Rook on e10 (-1,-4) slides to e11? No, e10->f11?
        // Wait: f11 is (0,-5). Its neighbors:
        // Orthogonal: (0,-4) f10, (-1,-4) e10, (1,-5) g10.
        // Diagonal: (-1,-3) e9, (1,-4) g9.
        // Put White Rook on e10 (-1,-4) guarding e10/f10? No, let White King stand at f9 (0,-3) guarding f10, e10, g10!
        //Wait: f9 (0,-3) distance to f11(0,-5) is 2. Neighbors of f9: (0,-4) f10, (-1,-3) e9, (1,-4) g9? Wait: (0,-3)+(1,-1)=(1,-4) g9!
        // And White Rook on c9 (-3,-2): slides along (1,-1) through d10(-2,-3), e10(-1,-4)? Wait: (-3,-2)+(1,-1)=(-2,-3) d9, (-1,-4) e10, (0,-5) f11!
        // Put White Rook on c8 (-3,-2) -> Wait: c8 is (-3,-2), e10 is (-1,-4), f11 is (0,-5)!
        // Let's put White Rook on d8 (-2,-3) -> (1,-1) doesn't hit f11. Put White Rook on c8 (-3,-2)? Wait: c8 is (-3,-2), + (1,-1) = (-2,-3) d9, + (2,-2) = (-1,-4) e10, + (3,-3) = (0,-5) f11!
        // Wait: let's put White Rook on c7 (-3,-1): slides to c8 (-3,-2) delivering checkmate along (-3,-2)->(0,-5)?
        Piece?[] board = new Piece?[Hex.CellCount];
        board[Hex.Parse("f11").Index] = new Piece(PieceColor.Black, PieceKind.King); // (0,-5)
        board[Hex.Parse("f9").Index] = new Piece(PieceColor.White, PieceKind.King);  // (0,-3) covers f10(0,-4), e9(-1,-3), g9(1,-4)
        board[Hex.Parse("e8").Index] = new Piece(PieceColor.White, PieceKind.Queen); // (-1,-2) -> wait: let's use White Queen on e9? No, put White Queen on d9 (-2,-3) moving to e10 (-1,-4) or f10 (0,-4) mate!
        // Check f10 (0,-4): adjacent to f9 White King (protected!), attacks f11 (0,-5), e10 (-1,-4), g10 (1,-5), e9 (-1,-3), g9 (1,-4)!
        board[Hex.Parse("e8").Index] = null;
        board[Hex.Parse("d7").Index] = new Piece(PieceColor.White, PieceKind.Queen); // (-2,-1) -> orthogonal (0,-1) to d8,d9; diagonal (2,-3)? No: (-2,-1) + 3*(0,-1) no.
        // Put White Queen on c10? No, c file goes up to c8 (-3,-2)!
        // Put White Queen on d9 (-2,-3): orthogonal (1,0) reaches (-1,-3) e9, (0,-3) f9, Wait: (-2,-3) + (1,0) = (-1,-3) e9, + (1,-1)? No, (-2,-3) + (2,-1) = (0,-4) f10!! That's a diagonal Queen move!
        board[Hex.Parse("d7").Index] = null;
        board[Hex.Parse("d9").Index] = new Piece(PieceColor.White, PieceKind.Queen);

        GameState state = GameState.FromBoard([.. board], PieceColor.White);
        HexSearchEngine engine = new(new FakeTimeProvider(), new Random(42));

        SearchResult result = await engine.ChooseMoveAsync(state, AiDifficulty.Club);

        Assert.True(state.IsLegalMove(result.BestMove));
        GameState after = state.ApplyMove(result.BestMove);
        Assert.Equal(GameStatus.Checkmate, after.Result.Status);
        Assert.Equal(PieceColor.White, after.Result.Winner);
    }

    [Theory]
    [InlineData(AiDifficulty.Casual)]
    [InlineData(AiDifficulty.Club)]
    [InlineData(AiDifficulty.Tactical)]
    public async Task All_difficulty_presets_produce_legal_opening_moves_deterministically(AiDifficulty difficulty)
    {
        GameState initial = GameState.CreateInitial();
        HexSearchEngine engine1 = new(new FakeTimeProvider(), new Random(123));
        HexSearchEngine engine2 = new(new FakeTimeProvider(), new Random(123));

        SearchResult res1 = await engine1.ChooseMoveAsync(initial, difficulty);
        SearchResult res2 = await engine2.ChooseMoveAsync(initial, difficulty);

        Assert.True(initial.IsLegalMove(res1.BestMove));
        Assert.Equal(res1.BestMove, res2.BestMove);
        Assert.True(res1.NodesSearched >= 1);
    }
}
