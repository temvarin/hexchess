namespace HexChess.Domain;

/// <summary>
/// Deterministic 64-bit Zobrist position hashing for repetition detection and transposition tables.
/// </summary>
internal static class ZobristHash
{
    private const int PieceSlotCount = 12;
    private static readonly ulong[] PieceKeys = BuildTable(Hex.CellCount * PieceSlotCount, 0x243F6A8885A308D3UL);
    private static readonly ulong[] EnPassantKeys = BuildTable(Hex.CellCount, 0x13198A2E03707344UL);
    private static readonly ulong SideToMoveKey = NextSplitMix(0xA4093822299F31D0UL);

    public static ulong Compute(ReadOnlySpan<Piece?> board, PieceColor sideToMove, Hex? enPassantTarget)
    {
        ulong hash = 0;
        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (board[i] is Piece piece)
            {
                hash ^= PieceKey(i, piece);
            }
        }

        if (sideToMove == PieceColor.Black)
        {
            hash ^= SideToMoveKey;
        }

        if (enPassantTarget is Hex ep)
        {
            hash ^= EnPassantKeys[ep.Index];
        }

        return hash;
    }

    public static ulong PieceKey(int hexIndex, Piece piece)
    {
        int slot = ((int)piece.Color * 6) + (int)piece.Kind;
        return PieceKeys[(hexIndex * PieceSlotCount) + slot];
    }

    public static ulong SideKey() => SideToMoveKey;

    public static ulong EnPassantKey(Hex target) => EnPassantKeys[target.Index];

    private static ulong[] BuildTable(int count, ulong seed)
    {
        ulong[] values = new ulong[count];
        ulong state = seed;
        for (int i = 0; i < count; i++)
        {
            state = NextSplitMix(state);
            values[i] = state;
        }

        return values;
    }

    private static ulong NextSplitMix(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }
}
