namespace PapanKlasik.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "PapanKlasik";
    public static string Subtitle => T("Studio Permainan Papan Reversi & Empat Beruntun", "Reversi & Connect Four Classic Board Studio");
    public static string GameReversi => T("Reversi 8x8", "Reversi 8x8");
    public static string GameConnect4 => T("Empat Beruntun", "Connect Four");
    public static string ModeVsAi => T("Lawan AI", "vs AI");
    public static string Mode2P => T("2 Pemain", "2 Players");
    public static string NewGame => T("Permainan Baru", "New Game");
    public static string SaveStats => T("Simpan Skor", "Save Stats");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string TurnSec => T("GILIRAN & STATUS", "TURN & STATUS");
    public static string ScoreSec => T("SKOR PAPAN AKTIF", "ACTIVE BOARD SCORE");
    public static string SessionSec => T("CATATAN KEMENANGAN", "SESSION RECORD");
    public static string RulesSec => T("ATURAN SINGKAT", "QUICK RULES");

    public static string Player1Rev => T("Hitam (Anda)", "Black (You)");
    public static string Player2Rev => T("Putih (AI/P2)", "White (AI/P2)");
    public static string Player1C4 => T("Merah (Anda)", "Crimson (You)");
    public static string Player2C4 => T("Emas (AI/P2)", "Gold (AI/P2)");

    public static string YourTurn => T("Giliran Pemain 1", "Player 1's Turn");
    public static string P2Turn => T("Giliran Pemain 2 / AI", "Player 2 / AI Turn");
    public static string WinP1 => T("Pemain 1 Menang!", "Player 1 Wins!");
    public static string WinP2 => T("Pemain 2 / AI Menang!", "Player 2 / AI Wins!");
    public static string Draw => T("Permainan Seri!", "Game Draw!");

    public static string RulesReversi => T(
        "Apit keping lawan secara mendatar, tegak, atau diagonal untuk membaliknya. Titik bercahaya menunjukkan langkah sah. Kuasai 4 sudut papan!",
        "Sandwich opponent discs horizontally, vertically, or diagonally to flip them. Glowing dots mark legal moves. Control the 4 corners!");
    public static string RulesC4 => T(
        "Klik kolom mana saja untuk menjatuhkan keping. Susun 4 keping sewarna berurutan secara mendatar, tegak, atau diagonal sebelum AI mendahului!",
        "Click any column to drop your token. Connect 4 in a row horizontally, vertically, or diagonally before the Alpha-Beta AI blocks you!");
    public static string SavedToast => T("Catatan skor disimpan ke ", "Scoreboard saved to ");
    public static string FooterHint => T("Klik petak/kolom pada papan untuk melangkah · AI Alpha-Beta & Heuristik Sudut", "Click any highlighted square or column to play · Alpha-Beta & Corner-Heuristic AI");
}
