using HexChess.Domain;

namespace HexChess.App.Localization;

/// <summary>
/// Compile-time-checked localization catalog for English, German, and Russian.
/// Zero reflection and zero untyped resource keys keep Blazor WebAssembly trimming-safe.
/// </summary>
public sealed record UiText
{
#pragma warning disable CS1591 // Individual localized string properties are self-describing; catalog types and methods carry XML docs.
    // Navigation & Chrome
    public required string AppName { get; init; }
    public required string VariantLabel { get; init; }
    public required string NavPlay { get; init; }
    public required string NavOnline { get; init; }
    public required string NavRules { get; init; }
    public required string OfflineBadge { get; init; }
    public required string ThemeEditorial { get; init; }
    public required string ThemeConstructivist { get; init; }
    public required string SkinStaunton { get; init; }
    public required string SkinGeometric { get; init; }
    public required string ToggleLight { get; init; }
    public required string ToggleDark { get; init; }

    // Play Mode & Controls
    public required string GameMode { get; init; }
    public required string ModeAi { get; init; }
    public required string ModePassAndPlay { get; init; }
    public required string ModeOnline { get; init; }
    public required string Strength { get; init; }
    public required string DiffCasual { get; init; }
    public required string DiffClub { get; init; }
    public required string DiffTactical { get; init; }
    public required string PlayAs { get; init; }
    public required string White { get; init; }
    public required string Black { get; init; }
    public required string RandomSide { get; init; }
    public required string You { get; init; }
    public required string Computer { get; init; }
    public required string PlayerOne { get; init; }
    public required string PlayerTwo { get; init; }
    public required string YourTurn { get; init; }
    public required string OpponentTurn { get; init; }
    public required string Thinking { get; init; }
    public required string MovesHeading { get; init; }
    public required string NoMovesYet { get; init; }
    public required string CapturedLabel { get; init; }
    public required string Undo { get; init; }
    public required string Flip { get; init; }
    public required string Coords { get; init; }
    public required string NewGame { get; init; }
    public required string PromotePawnTitle { get; init; }

    // Status & Results
    public required string CheckLabel { get; init; }
    public required string CheckmateTitle { get; init; }
    public required string StalemateTitle { get; init; }
    public required string StalemateGlinskiNote { get; init; }
    public required string DrawRepetition { get; init; }
    public required string DrawFiftyMove { get; init; }
    public required string DrawInsufficient { get; init; }
    public required string ResignedLabel { get; init; }
    public required string AgreedDrawLabel { get; init; }
    public required string WinsSuffix { get; init; }

    // Piece Names
    public required string Pawn { get; init; }
    public required string Knight { get; init; }
    public required string Bishop { get; init; }
    public required string Rook { get; init; }
    public required string Queen { get; init; }
    public required string King { get; init; }

    // Online Room (Human-First Copy)
    public required string OnlineTitle { get; init; }
    public required string OnlineSubtitle { get; init; }
    public required string CreatePrivateGame { get; init; }
    public required string JoinByCodeLabel { get; init; }
    public required string JoinButton { get; init; }
    public required string CopyInviteLink { get; init; }
    public required string LinkCopied { get; init; }
    public required string GameCodeLabel { get; init; }
    public required string WaitingForFriend { get; init; }
    public required string ShareLinkHint { get; init; }
    public required string WakingServerBanner { get; init; }
    public required string ReconnectingBanner { get; init; }
    public required string FriendDisconnectedBanner { get; init; }
    public required string ConnectedLabel { get; init; }
    public required string OfflineLabel { get; init; }
    public required string SpectatorNotice { get; init; }
    public required string RoomNotFound { get; init; }
    public required string OfferDraw { get; init; }
    public required string DrawOfferedBanner { get; init; }
    public required string Accept { get; init; }
    public required string Decline { get; init; }
    public required string Resign { get; init; }
    public required string Rematch { get; init; }
    public required string GoToRematch { get; init; }

    // Rules Guide
    public required string RulesTitle { get; init; }
    public required string RulesSubtitle { get; init; }
    public required string PawnRuleTitle { get; init; }
    public required string PawnRuleBody { get; init; }
    public required string RookRuleTitle { get; init; }
    public required string RookRuleBody { get; init; }
    public required string BishopRuleTitle { get; init; }
    public required string BishopRuleBody { get; init; }
    public required string KnightRuleTitle { get; init; }
    public required string KnightRuleBody { get; init; }
    public required string QueenRuleTitle { get; init; }
    public required string QueenRuleBody { get; init; }
    public required string KingRuleTitle { get; init; }
    public required string KingRuleBody { get; init; }
    public required string KeyRulesHeading { get; init; }
    public required string KeyRuleCastling { get; init; }
    public required string KeyRuleDoubleStep { get; init; }
    public required string KeyRuleStalemate { get; init; }
    public required string BoardTipTitle { get; init; }
    public required string BoardTipBody { get; init; }
#pragma warning restore CS1591

    /// <summary>Returns the localized piece name.</summary>
    public string PieceName(PieceKind kind) => kind switch
    {
        PieceKind.Pawn => Pawn,
        PieceKind.Knight => Knight,
        PieceKind.Bishop => Bishop,
        PieceKind.Rook => Rook,
        PieceKind.Queen => Queen,
        PieceKind.King => King,
        _ => Pawn
    };

    /// <summary>Returns the localized color name.</summary>
    public string ColorName(PieceColor color) => color == PieceColor.White ? White : Black;

    /// <summary>Gets the catalog matching <paramref name="language"/>.</summary>
    public static UiText For(AppLanguage language) => language switch
    {
        AppLanguage.De => De,
        AppLanguage.Ru => Ru,
        _ => En
    };

    /// <summary>English catalog.</summary>
    public static UiText En { get; } = new()
    {
        AppName = "HexChess",
        VariantLabel = "Gliński · 91",
        NavPlay = "Play",
        NavOnline = "Play a Friend",
        NavRules = "Rules",
        OfflineBadge = "Works Offline",
        ThemeEditorial = "Editorial Warm",
        ThemeConstructivist = "1936 Constructivist",
        SkinStaunton = "Staunton",
        SkinGeometric = "Geometric 1936",
        ToggleLight = "Light",
        ToggleDark = "Dark",

        GameMode = "Game Mode",
        ModeAi = "vs. AI",
        ModePassAndPlay = "Pass & Play",
        ModeOnline = "Play a Friend",
        Strength = "Strength",
        DiffCasual = "Casual",
        DiffClub = "Club",
        DiffTactical = "Tactical",
        PlayAs = "Play as",
        White = "White",
        Black = "Black",
        RandomSide = "Random",
        You = "You",
        Computer = "Computer",
        PlayerOne = "Player 1",
        PlayerTwo = "Player 2",
        YourTurn = "Your move",
        OpponentTurn = "Waiting…",
        Thinking = "Thinking…",
        MovesHeading = "Moves",
        NoMovesYet = "No moves played yet.",
        CapturedLabel = "Captured",
        Undo = "Undo",
        Flip = "Flip",
        Coords = "Coords",
        NewGame = "New",
        PromotePawnTitle = "Promote Pawn",

        CheckLabel = "Check",
        CheckmateTitle = "Checkmate",
        StalemateTitle = "Stalemate (¾–¼)",
        StalemateGlinskiNote = "In Gliński's Hexagonal Chess, delivering stalemate earns 0.75 points and the stalemated player receives 0.25.",
        DrawRepetition = "Draw by threefold repetition",
        DrawFiftyMove = "Draw by 50-move rule",
        DrawInsufficient = "Draw by insufficient material",
        ResignedLabel = "Resignation",
        AgreedDrawLabel = "Draw by agreement",
        WinsSuffix = "wins",

        Pawn = "Pawn",
        Knight = "Knight",
        Bishop = "Bishop",
        Rook = "Rook",
        Queen = "Queen",
        King = "King",

        OnlineTitle = "Play a Friend Online",
        OnlineSubtitle = "Start a private game and share one link. No sign-up needed — your game stays saved if either player refreshes or steps away.",
        CreatePrivateGame = "Create Private Game",
        JoinByCodeLabel = "Or enter a game code",
        JoinButton = "Join",
        CopyInviteLink = "Copy Invite Link",
        LinkCopied = "Link copied!",
        GameCodeLabel = "Game Code",
        WaitingForFriend = "Waiting for friend",
        ShareLinkHint = "Share this link with your friend. Play begins as soon as they open it.",
        WakingServerBanner = "Waking game server… usually takes a few seconds. Your saved moves are safe.",
        ReconnectingBanner = "Connection interrupted — reconnecting automatically…",
        FriendDisconnectedBanner = "Your friend disconnected. You can wait here, play if it is your move, or return via this link anytime.",
        ConnectedLabel = "Connected",
        OfflineLabel = "Offline",
        SpectatorNotice = "Both seats are taken — watching as spectator.",
        RoomNotFound = "This game room was not found or has expired.",
        OfferDraw = "Offer Draw",
        DrawOfferedBanner = "Your opponent offered a draw.",
        Accept = "Accept",
        Decline = "Decline",
        Resign = "Resign",
        Rematch = "Rematch",
        GoToRematch = "Open Rematch",

        RulesTitle = "How Gliński's Pieces Move",
        RulesSubtitle = "Select any piece to inspect its legal moves and captures on the 91-hex board.",
        PawnRuleTitle = "Pawn (9 per side)",
        PawnRuleBody = "Advances 1 hex straight up its file (or 2 from any friendly pawn starting square). Captures obliquely forward-left or forward-right across adjacent edges — never through corners. En passant applies on double steps.",
        RookRuleTitle = "Rook (2 per side)",
        RookRuleBody = "Glides any distance in the 6 orthogonal directions straight through hexagon edges.",
        BishopRuleTitle = "Bishop (3 per side)",
        BishopRuleBody = "Glides any distance in the 6 diagonal directions through hexagon corners. Always stays on its starting shade, so each side has three bishops.",
        KnightRuleTitle = "Knight (2 per side)",
        KnightRuleBody = "Jumps 2 hexes along an edge direction, then turns 60° for 1 more step — up to 12 landing hexes from the center, leaping over other pieces.",
        QueenRuleTitle = "Queen (1 per side)",
        QueenRuleBody = "Combines Rook and Bishop for 12 total rays radiating across the 91-hex board.",
        KingRuleTitle = "King (1 per side)",
        KingRuleBody = "Steps 1 hex in any of the 12 orthogonal or diagonal directions. Castling does not exist in Gliński's Chess.",
        KeyRulesHeading = "Three Key Gliński Rules",
        KeyRuleCastling = "No castling — king safety comes from the 9-pawn chevron and three bishops.",
        KeyRuleDoubleStep = "Regaining double-step — a pawn capturing onto any friendly pawn's starting hex regains its 2-step advance.",
        KeyRuleStalemate = "Stalemate is ¾–¼ — delivering stalemate awards 0.75 points (stalemated side receives 0.25).",
        BoardTipTitle = "Three-Color Board",
        BoardTipBody = "Each bishop stays on its starting shade (Light, Medium, or Dark) for the entire game — which is why each player starts with three bishops on f1, f2, and f3."
    };

    /// <summary>German catalog with idiomatic chess terms.</summary>
    public static UiText De { get; } = new()
    {
        AppName = "HexChess",
        VariantLabel = "Gliński · 91",
        NavPlay = "Spielen",
        NavOnline = "Mit Freunden",
        NavRules = "Regeln",
        OfflineBadge = "Offline bereit",
        ThemeEditorial = "Editorial Warm",
        ThemeConstructivist = "1936 Konstruktivismus",
        SkinStaunton = "Staunton",
        SkinGeometric = "Geometrisch 1936",
        ToggleLight = "Hell",
        ToggleDark = "Dunkel",

        GameMode = "Spielmodus",
        ModeAi = "Gegen KI",
        ModePassAndPlay = "Zu zweit",
        ModeOnline = "Mit Freunden",
        Strength = "Spielstärke",
        DiffCasual = "Locker",
        DiffClub = "Klub",
        DiffTactical = "Taktisch",
        PlayAs = "Farbe",
        White = "Weiß",
        Black = "Schwarz",
        RandomSide = "Zufall",
        You = "Du",
        Computer = "Computer",
        PlayerOne = "Spieler 1",
        PlayerTwo = "Spieler 2",
        YourTurn = "Du ziehst",
        OpponentTurn = "Wartet…",
        Thinking = "Denkt nach…",
        MovesHeading = "Züge",
        NoMovesYet = "Noch keine Züge gespielt.",
        CapturedLabel = "Geschlagen",
        Undo = "Zurück",
        Flip = "Drehen",
        Coords = "Felder",
        NewGame = "Neu",
        PromotePawnTitle = "Bauernumwandlung",

        CheckLabel = "Schach",
        CheckmateTitle = "Schachmatt",
        StalemateTitle = "Patt (¾–¼)",
        StalemateGlinskiNote = "Im Gliński-Schach erhält die pattsetzende Seite 0,75 Punkte und die pattgesetzte Seite 0,25 Punkte.",
        DrawRepetition = "Remis durch dreimalige Stellungswiederholung",
        DrawFiftyMove = "Remis nach der 50-Züge-Regel",
        DrawInsufficient = "Remis wegen ungenügenden Materials",
        ResignedLabel = "Aufgabe",
        AgreedDrawLabel = "Einvernehmliches Remis",
        WinsSuffix = "gewinnt",

        Pawn = "Bauer",
        Knight = "Springer",
        Bishop = "Läufer",
        Rook = "Turm",
        Queen = "Dame",
        King = "König",

        OnlineTitle = "Online mit Freunden spielen",
        OnlineSubtitle = "Erstelle eine private Partie und teile den Link. Keine Anmeldung nötig — die Partie bleibt gespeichert, auch wenn jemand neu lädt oder pausiert.",
        CreatePrivateGame = "Private Partie erstellen",
        JoinByCodeLabel = "Oder Partie-Code eingeben",
        JoinButton = "Beitreten",
        CopyInviteLink = "Einladungslink kopieren",
        LinkCopied = "Link kopiert!",
        GameCodeLabel = "Partie-Code",
        WaitingForFriend = "Wartet auf Mitspieler",
        ShareLinkHint = "Teile diesen Link mit deinem Freund. Sobald er ihn öffnet, beginnt die Partie.",
        WakingServerBanner = "Spielserver startet… dauert meist wenige Sekunden. Dein Spielstand ist sicher.",
        ReconnectingBanner = "Verbindung unterbrochen — verbinde automatisch neu…",
        FriendDisconnectedBanner = "Dein Mitspieler hat die Verbindung verloren. Du kannst warten, deinen Zug machen oder später über diesen Link zurückkehren.",
        ConnectedLabel = "Verbunden",
        OfflineLabel = "Offline",
        SpectatorNotice = "Beide Plätze sind belegt — du schaust als Zuschauer zu.",
        RoomNotFound = "Diese Partie wurde nicht gefunden oder ist abgelaufen.",
        OfferDraw = "Remis anbieten",
        DrawOfferedBanner = "Dein Gegner bietet Remis an.",
        Accept = "Annehmen",
        Decline = "Ablehnen",
        Resign = "Aufgeben",
        Rematch = "Revanche",
        GoToRematch = "Zur Revanche",

        RulesTitle = "So ziehen Glińskis Figuren",
        RulesSubtitle = "Wähle eine Figur, um ihre Züge und Schlagfelder auf dem 91-Felder-Brett zu sehen.",
        PawnRuleTitle = "Bauer (9 pro Seite)",
        PawnRuleBody = "Zieht 1 Feld geradeaus entlang seiner Linie (oder 2 von jedem Startfeld eines eigenen Bauern). Schlägt schräg vorwärts über benachbarte Kanten — nicht durch Ecken. En passant gilt nach Doppelschritten.",
        RookRuleTitle = "Turm (2 pro Seite)",
        RookRuleBody = "Zieht beliebig weit in den 6 orthogonalen Richtungen direkt durch die Kanten der Sechsecke.",
        BishopRuleTitle = "Läufer (3 pro Seite)",
        BishopRuleBody = "Zieht beliebig weit in den 6 diagonalen Richtungen durch die Ecken. Bleibt immer auf seiner Farbe, daher drei Läufer pro Spieler.",
        KnightRuleTitle = "Springer (2 pro Seite)",
        KnightRuleBody = "Springt 2 Felder entlang einer Kantenrichtung und biegt um 60° ab — bis zu 12 Zielfelder aus der Mitte, springt über Figuren.",
        QueenRuleTitle = "Dame (1 pro Seite)",
        QueenRuleBody = "Vereint Turm und Läufer und beherrscht alle 12 Richtungen über das gesamte Brett.",
        KingRuleTitle = "König (1 pro Seite)",
        KingRuleBody = "Zieht 1 Feld in eine der 12 Richtungen. Eine Rochade gibt es im Gliński-Schach nicht.",
        KeyRulesHeading = "Drei wichtige Gliński-Regeln",
        KeyRuleCastling = "Keine Rochade — der dichte 9-Bauern-Keil und drei Läufer schützen den König.",
        KeyRuleDoubleStep = "Doppelschritt zurückgewinnen — schlägt ein Bauer auf ein Startfeld eines eigenen Bauern, darf er wieder 2 Felder ziehen.",
        KeyRuleStalemate = "Patt zählt ¾–¼ — wer Patt setzt, erhält 0,75 Punkte (die pattgesetzte Seite 0,25).",
        BoardTipTitle = "Dreifarbiges Brett",
        BoardTipBody = "Jeder Läufer bleibt die ganze Partie auf seiner Ausgangsfarbe (Hell, Mittel, Dunkel) — darum beginnt jede Seite mit drei Läufern auf f1, f2 und f3."
    };

    /// <summary>Russian catalog with idiomatic chess terms.</summary>
    public static UiText Ru { get; } = new()
    {
        AppName = "HexChess",
        VariantLabel = "Глинский · 91",
        NavPlay = "Играть",
        NavOnline = "С другом",
        NavRules = "Правила",
        OfflineBadge = "Работает офлайн",
        ThemeEditorial = "Тёплая редакция",
        ThemeConstructivist = "Конструктивизм 1936",
        SkinStaunton = "Стаунтон",
        SkinGeometric = "Геометрия 1936",
        ToggleLight = "Светлая",
        ToggleDark = "Тёмная",

        GameMode = "Режим игры",
        ModeAi = "Против ИИ",
        ModePassAndPlay = "На одном экране",
        ModeOnline = "С другом",
        Strength = "Сложность",
        DiffCasual = "Лёгкий",
        DiffClub = "Клубный",
        DiffTactical = "Тактический",
        PlayAs = "Ваш цвет",
        White = "Белые",
        Black = "Чёрные",
        RandomSide = "Случайно",
        You = "Вы",
        Computer = "Компьютер",
        PlayerOne = "Игрок 1",
        PlayerTwo = "Игрок 2",
        YourTurn = "Ваш ход",
        OpponentTurn = "Ожидание…",
        Thinking = "Думает…",
        MovesHeading = "Ходы",
        NoMovesYet = "Ходов пока нет.",
        CapturedLabel = "Взятия",
        Undo = "Отмена",
        Flip = "Переворот",
        Coords = "Коорд.",
        NewGame = "Новая",
        PromotePawnTitle = "Превращение пешки",

        CheckLabel = "Шах",
        CheckmateTitle = "Мат",
        StalemateTitle = "Пат (¾–¼)",
        StalemateGlinskiNote = "В шахматах Глинского поставивший пат получает 0,75 очка, а запатованный игрок — 0,25.",
        DrawRepetition = "Ничья троекратным повторением",
        DrawFiftyMove = "Ничья по правилу 50 ходов",
        DrawInsufficient = "Ничья из-за недостаточности материала",
        ResignedLabel = "Сдача",
        AgreedDrawLabel = "Согласие на ничью",
        WinsSuffix = "побеждают",

        Pawn = "Пешка",
        Knight = "Конь",
        Bishop = "Слон",
        Rook = "Ладья",
        Queen = "Ферзь",
        King = "Король",

        OnlineTitle = "Сыграть с другом по сети",
        OnlineSubtitle = "Создайте приватную партию и отправьте ссылку. Регистрация не нужна — партия сохраняется, даже если оба игрока закроют вкладку.",
        CreatePrivateGame = "Создать приватную игру",
        JoinByCodeLabel = "Или введите код партии",
        JoinButton = "Войти",
        CopyInviteLink = "Скопировать ссылку",
        LinkCopied = "Ссылка скопирована!",
        GameCodeLabel = "Код партии",
        WaitingForFriend = "Ждём друга",
        ShareLinkHint = "Отправьте эту ссылку другу. Игра начнётся сразу, как только он её откроет.",
        WakingServerBanner = "Запускаем игровой сервер… обычно это занимает пару секунд. Ваши ходы в безопасности.",
        ReconnectingBanner = "Связь прервалась — переподключаемся автоматически…",
        FriendDisconnectedBanner = "Соперник отключился. Можно подождать здесь, сделать свой ход или вернуться по этой ссылке позже.",
        ConnectedLabel = "В сети",
        OfflineLabel = "Не в сети",
        SpectatorNotice = "Оба места заняты — вы смотрите партию как зритель.",
        RoomNotFound = "Комната не найдена или срок её хранения истёк.",
        OfferDraw = "Предложить ничью",
        DrawOfferedBanner = "Соперник предлагает ничью.",
        Accept = "Принять",
        Decline = "Отклонить",
        Resign = "Сдаться",
        Rematch = "Реванш",
        GoToRematch = "Открыть реванш",

        RulesTitle = "Как ходят фигуры Глинского",
        RulesSubtitle = "Выберите фигуру, чтобы увидеть её ходы и взятия на доске из 91 поля.",
        PawnRuleTitle = "Пешка (9 у каждой стороны)",
        PawnRuleBody = "Идёт на 1 поле прямо по вертикали (или на 2 с любого начального поля своей пешки). Бьёт наискосок вперёд через соседнее ребро — не через вершину! Работает взятие на проходе.",
        RookRuleTitle = "Ладья (2 у каждой стороны)",
        RookRuleBody = "Ходит на любое число полей в 6 ортогональных направлениях через рёбра шестиугольников.",
        BishopRuleTitle = "Слон (3 у каждой стороны)",
        BishopRuleBody = "Ходит на любое число полей в 6 диагональных направлениях через вершины. Не меняет цвет поля, поэтому у каждого три слона.",
        KnightRuleTitle = "Конь (2 у каждой стороны)",
        KnightRuleBody = "Прыгает на 2 поля через рёбра и поворачивает на 60° ещё на 1 поле — до 12 полей из центра, перепрыгивая через фигуры.",
        QueenRuleTitle = "Ферзь (1 у каждой стороны)",
        QueenRuleBody = "Сочетает ходы ладьи и слона — все 12 направлений по доске.",
        KingRuleTitle = "Король (1 у каждой стороны)",
        KingRuleBody = "Делает шаг на 1 поле в любом из 12 направлений. Рокировки в шахматах Глинского нет.",
        KeyRulesHeading = "Три главных правила Глинского",
        KeyRuleCastling = "Нет рокировки — короля прикрывают 9 пешек «клином» и три слона.",
        KeyRuleDoubleStep = "Возврат двойного хода — если пешка взятием встала на начальное поле любой своей пешки, она снова может пойти на 2 поля.",
        KeyRuleStalemate = "Пат оценивается как ¾–¼ — поставивший пат получает 0,75 очка (запатованный — 0,25).",
        BoardTipTitle = "Трёхцветная доска",
        BoardTipBody = "Каждый слон всю партию остаётся на своём оттенке поля — именно поэтому у каждого игрока с начала партии три слона на f1, f2 и f3."
    };
}
