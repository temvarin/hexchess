using System.Text.Json;
using System.Text.Json.Serialization;
using HexChess.App.Infrastructure;
using HexChess.Contracts;
using HexChess.Domain;
using HexChess.Engine;

namespace HexChess.App.Features.Play;

/// <summary>
/// Local play mode (against the WASM AI or pass-and-play on one device).
/// </summary>
public enum LocalPlayMode
{
    /// <summary>Single player vs. <see cref="HexSearchEngine"/>.</summary>
    VsAi = 0,

    /// <summary>Two players sharing one device.</summary>
    PassAndPlay = 1
}

internal sealed record SavedLocalGame(
    int SchemaVersion,
    LocalPlayMode Mode,
    AiDifficulty Difficulty,
    PieceColor HumanColor,
    List<MoveDto> Moves);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SavedLocalGame))]
internal partial class LocalGameJsonContext : JsonSerializerContext;

/// <summary>
/// Manages local game state, undo stack, WASM AI turns, and <c>localStorage</c> persistence.
/// </summary>
public sealed class LocalGameSession
{
    private const string StorageKey = "hexchess.localgame.v1";

    private readonly HexSearchEngine _engine;
    private readonly IBrowserInterop _browser;
    private readonly Stack<GameState> _undoStack = new();

    /// <summary>Initializes the local game session.</summary>
    public LocalGameSession(HexSearchEngine engine, IBrowserInterop browser)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _browser = browser ?? throw new ArgumentNullException(nameof(browser));
    }

    /// <summary>Current board and rule state.</summary>
    public GameState State { get; private set; } = GameState.CreateInitial();

    /// <summary>Active local play mode.</summary>
    public LocalPlayMode Mode { get; private set; } = LocalPlayMode.VsAi;

    /// <summary>Active AI difficulty preset.</summary>
    public AiDifficulty Difficulty { get; private set; } = AiDifficulty.Club;

    /// <summary>Side controlled by the human player in <see cref="LocalPlayMode.VsAi"/>.</summary>
    public PieceColor HumanColor { get; private set; } = PieceColor.White;

    /// <summary>True while the WASM engine is evaluating a response.</summary>
    public bool IsAiThinking { get; private set; }

    /// <summary>True when a move is allowed from the local user right now.</summary>
    public bool CanHumanMove =>
        !IsAiThinking &&
        !State.Result.IsGameOver &&
        (Mode == LocalPlayMode.PassAndPlay || State.SideToMove == HumanColor);

    /// <summary>Raised whenever local game state changes.</summary>
    public event Action? Changed;

    /// <summary>Restores any saved local game from browser storage.</summary>
    public async Task InitializeAsync()
    {
        string? raw = await _browser.GetStorageItemAsync(StorageKey).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        try
        {
            SavedLocalGame? saved = JsonSerializer.Deserialize(raw, LocalGameJsonContext.Default.SavedLocalGame);
            if (saved is null || saved.SchemaVersion != 1)
            {
                return;
            }

            Mode = saved.Mode;
            Difficulty = saved.Difficulty;
            HumanColor = saved.HumanColor;
            _undoStack.Clear();

            GameState replayed = GameState.CreateInitial();
            foreach (MoveDto dto in saved.Moves)
            {
                if (!Move.TryParseUci($"{dto.From}{dto.To}{dto.Promotion}", out Move move) ||
                    !replayed.TryApplyMove(move, out GameState next))
                {
                    break;
                }

                _undoStack.Push(replayed);
                replayed = next;
            }

            State = replayed;
            Changed?.Invoke();

            if (Mode == LocalPlayMode.VsAi && !State.Result.IsGameOver && State.SideToMove != HumanColor)
            {
                await TriggerAiTurnAsync().ConfigureAwait(false);
            }
        }
        catch (JsonException)
        {
            // Ignore corrupted local save cleanly without blocking startup.
        }
    }

    /// <summary>Starts a fresh local game with the requested configuration.</summary>
    public async Task StartNewGameAsync(LocalPlayMode mode, AiDifficulty difficulty, PieceColor humanColor)
    {
        Mode = mode;
        Difficulty = difficulty;
        HumanColor = humanColor;
        _undoStack.Clear();
        State = GameState.CreateInitial();
        await SaveAsync().ConfigureAwait(false);
        Changed?.Invoke();

        if (Mode == LocalPlayMode.VsAi && HumanColor == PieceColor.Black)
        {
            await TriggerAiTurnAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Applies a legal human move and triggers the AI reply if playing vs. AI.</summary>
    public async Task<bool> ApplyHumanMoveAsync(Move move)
    {
        if (!CanHumanMove || !State.TryApplyMove(move, out GameState next))
        {
            return false;
        }

        _undoStack.Push(State);
        State = next;
        await SaveAsync().ConfigureAwait(false);
        Changed?.Invoke();

        if (Mode == LocalPlayMode.VsAi && !State.Result.IsGameOver)
        {
            await TriggerAiTurnAsync().ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Reverts the last human turn (2 plies in vs. AI when possible, 1 ply in pass-and-play).</summary>
    public async Task UndoAsync()
    {
        if (IsAiThinking || _undoStack.Count == 0)
        {
            return;
        }

        if (Mode == LocalPlayMode.VsAi && State.SideToMove == HumanColor && _undoStack.Count >= 2)
        {
            _undoStack.Pop();
            State = _undoStack.Pop();
        }
        else
        {
            State = _undoStack.Pop();
        }

        await SaveAsync().ConfigureAwait(false);
        Changed?.Invoke();
    }

    private async Task TriggerAiTurnAsync()
    {
        IsAiThinking = true;
        Changed?.Invoke();
        try
        {
            SearchResult result = await _engine.ChooseMoveAsync(State, Difficulty).ConfigureAwait(false);
            if (State.TryApplyMove(result.BestMove, out GameState next))
            {
                _undoStack.Push(State);
                State = next;
                await SaveAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            IsAiThinking = false;
            Changed?.Invoke();
        }
    }

    private ValueTask SaveAsync()
    {
        List<MoveDto> moves = new(State.History.Length);
        foreach (MoveRecord rec in State.History)
        {
            string? promo = rec.Move.Promotion.HasValue
                ? new Piece(PieceColor.White, rec.Move.Promotion.Value).ToPieceLetter().ToString()
                : null;
            moves.Add(new MoveDto(rec.Move.From.ToNotation(), rec.Move.To.ToNotation(), promo));
        }

        SavedLocalGame payload = new(1, Mode, Difficulty, HumanColor, moves);
        string json = JsonSerializer.Serialize(payload, LocalGameJsonContext.Default.SavedLocalGame);
        return _browser.SetStorageItemAsync(StorageKey, json);
    }
}
