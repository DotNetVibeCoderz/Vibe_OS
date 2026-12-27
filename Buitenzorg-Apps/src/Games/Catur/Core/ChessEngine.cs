using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Catur.Core;

public enum GameStatus { Playing, Check, WhiteWinsMate, BlackWinsMate, DrawStalemate, Draw50Move, DrawMaterial, WhiteWinsTime, BlackWinsTime }

public readonly struct ChessMove
{
    public readonly int From;   // 0..63 (row*8 + col, row 0 = rank 8, row 7 = rank 1)
    public readonly int To;
    public readonly sbyte Promo; // 0 or 2..5 (unsigned piece type)
    public readonly bool IsEnPassant;
    public readonly bool IsCastle;

    public ChessMove(int from, int to, sbyte promo = 0, bool ep = false, bool castle = false)
    {
        From = from; To = to; Promo = promo; IsEnPassant = ep; IsCastle = castle;
    }

    public string Uci => ChessBoard.SqName(From) + ChessBoard.SqName(To) + (Promo switch { 5 => "q", 4 => "r", 3 => "b", 2 => "n", _ => "" });
}

public sealed class ChessPuzzle
{
    public string Id, TitleId, TitleEn, GoalId, GoalEn, Fen;
    public string Title => I18n.IsEn ? TitleEn : TitleId;
    public string Goal => I18n.IsEn ? GoalEn : GoalId;
}

/// <summary>
/// Full FIDE chess rules engine (castling, en passant, promotion, check/mate/stalemate,
/// 50-move, insufficient material, FEN, SAN, PGN) + Negamax Alpha-Beta Quiescence AI.
/// </summary>
public sealed class ChessBoard
{
    // Piece codes: +White / -Black; 1=P, 2=N, 3=B, 4=R, 5=Q, 6=K
    public const sbyte Empty = 0, Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6;
    public const int CastleWK = 1, CastleWQ = 2, CastleBK = 4, CastleBQ = 8;

    public readonly sbyte[] Sq = new sbyte[64];
    public bool WhiteToMove = true;
    public int Castling = 15;
    public int EpSquare = -1;
    public int HalfMoveClock;
    public int FullMoveNumber = 1;
    public int LastFrom = -1, LastTo = -1;

    public readonly List<string> SanHistory = new();
    public readonly List<sbyte> CapturedByWhite = new();
    public readonly List<sbyte> CapturedByBlack = new();

    readonly Stack<UndoState> _undo = new();

    struct UndoState
    {
        public ChessMove Move;
        public sbyte Moved, Captured;
        public int Castling, EpSquare, HalfMove, FullMove, LastFrom, LastTo;
        public bool WhiteTurn;
    }

    public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    public ChessBoard() { LoadFen(StartFen); }

    public static int Idx(int row, int col) => row * 8 + col;
    public static int Row(int sq) => sq >> 3;
    public static int Col(int sq) => sq & 7;
    public static string SqName(int sq) => $"{(char)('a' + (sq & 7))}{8 - (sq >> 3)}";

    public void LoadFen(string fen)
    {
        Array.Clear(Sq);
        SanHistory.Clear();
        CapturedByWhite.Clear();
        CapturedByBlack.Clear();
        _undo.Clear();
        LastFrom = LastTo = -1;

        var parts = (fen ?? StartFen).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int r = 0, c = 0;
        foreach (char ch in parts[0])
        {
            if (ch == '/') { r++; c = 0; }
            else if (ch >= '1' && ch <= '8') c += ch - '0';
            else
            {
                sbyte pc = char.ToLowerInvariant(ch) switch
                {
                    'p' => Pawn, 'n' => Knight, 'b' => Bishop, 'r' => Rook, 'q' => Queen, 'k' => King, _ => Empty
                };
                if (pc != Empty && r < 8 && c < 8) Sq[r * 8 + c] = char.IsUpper(ch) ? pc : (sbyte)-pc;
                c++;
            }
        }
        WhiteToMove = parts.Length < 2 || parts[1] == "w";
        Castling = 0;
        if (parts.Length >= 3)
        {
            if (parts[2].Contains('K')) Castling |= CastleWK;
            if (parts[2].Contains('Q')) Castling |= CastleWQ;
            if (parts[2].Contains('k')) Castling |= CastleBK;
            if (parts[2].Contains('q')) Castling |= CastleBQ;
        }
        EpSquare = -1;
        if (parts.Length >= 4 && parts[3].Length == 2 && parts[3][0] >= 'a' && parts[3][0] <= 'h' && parts[3][1] >= '1' && parts[3][1] <= '8')
            EpSquare = (8 - (parts[3][1] - '0')) * 8 + (parts[3][0] - 'a');
        HalfMoveClock = parts.Length >= 5 && int.TryParse(parts[4], out int hm) ? hm : 0;
        FullMoveNumber = parts.Length >= 6 && int.TryParse(parts[5], out int fm) ? fm : 1;
    }

    public string ToFen()
    {
        var sb = new StringBuilder();
        for (int r = 0; r < 8; r++)
        {
            if (r > 0) sb.Append('/');
            int emp = 0;
            for (int c = 0; c < 8; c++)
            {
                sbyte p = Sq[r * 8 + c];
                if (p == 0) emp++;
                else
                {
                    if (emp > 0) { sb.Append(emp); emp = 0; }
                    char ch = Math.Abs(p) switch { 1 => 'p', 2 => 'n', 3 => 'b', 4 => 'r', 5 => 'q', 6 => 'k', _ => '?' };
                    sb.Append(p > 0 ? char.ToUpperInvariant(ch) : ch);
                }
            }
            if (emp > 0) sb.Append(emp);
        }
        sb.Append(WhiteToMove ? " w " : " b ");
        string cs = ((Castling & CastleWK) != 0 ? "K" : "") + ((Castling & CastleWQ) != 0 ? "Q" : "")
                  + ((Castling & CastleBK) != 0 ? "k" : "") + ((Castling & CastleBQ) != 0 ? "q" : "");
        sb.Append(cs.Length > 0 ? cs : "-").Append(' ');
        sb.Append(EpSquare >= 0 ? SqName(EpSquare) : "-").Append(' ');
        sb.Append(HalfMoveClock).Append(' ').Append(FullMoveNumber);
        return sb.ToString();
    }

    public int FindKing(bool white)
    {
        sbyte target = white ? King : (sbyte)-King;
        for (int i = 0; i < 64; i++) if (Sq[i] == target) return i;
        return -1;
    }

    public bool IsSquareAttacked(int sq, bool byWhite)
    {
        int r = Row(sq), c = Col(sq);
        int sign = byWhite ? 1 : -1;

        // Pawns
        int pr = byWhite ? r + 1 : r - 1;
        if (pr >= 0 && pr < 8)
        {
            if (c > 0 && Sq[pr * 8 + c - 1] == sign * Pawn) return true;
            if (c < 7 && Sq[pr * 8 + c + 1] == sign * Pawn) return true;
        }
        // Knights
        ReadOnlySpan<int> kn = stackalloc int[] { -2, -1, -2, 1, -1, -2, -1, 2, 1, -2, 1, 2, 2, -1, 2, 1 };
        for (int i = 0; i < 16; i += 2)
        {
            int nr = r + kn[i], nc = c + kn[i + 1];
            if (nr >= 0 && nr < 8 && nc >= 0 && nc < 8 && Sq[nr * 8 + nc] == sign * Knight) return true;
        }
        // King
        for (int dr = -1; dr <= 1; dr++)
            for (int dc = -1; dc <= 1; dc++)
            {
                if (dr == 0 && dc == 0) continue;
                int nr = r + dr, nc = c + dc;
                if (nr >= 0 && nr < 8 && nc >= 0 && nc < 8 && Sq[nr * 8 + nc] == sign * King) return true;
            }
        // Bishops / Queens (diagonals)
        ReadOnlySpan<int> dDir = stackalloc int[] { -1, -1, -1, 1, 1, -1, 1, 1 };
        for (int i = 0; i < 8; i += 2)
        {
            int nr = r + dDir[i], nc = c + dDir[i + 1];
            while (nr >= 0 && nr < 8 && nc >= 0 && nc < 8)
            {
                sbyte p = Sq[nr * 8 + nc];
                if (p != 0) { if (p == sign * Bishop || p == sign * Queen) return true; break; }
                nr += dDir[i]; nc += dDir[i + 1];
            }
        }
        // Rooks / Queens (orthogonal)
        ReadOnlySpan<int> oDir = stackalloc int[] { -1, 0, 1, 0, 0, -1, 0, 1 };
        for (int i = 0; i < 8; i += 2)
        {
            int nr = r + oDir[i], nc = c + oDir[i + 1];
            while (nr >= 0 && nr < 8 && nc >= 0 && nc < 8)
            {
                sbyte p = Sq[nr * 8 + nc];
                if (p != 0) { if (p == sign * Rook || p == sign * Queen) return true; break; }
                nr += oDir[i]; nc += oDir[i + 1];
            }
        }
        return false;
    }

    public bool InCheck(bool white)
    {
        int k = FindKing(white);
        return k >= 0 && IsSquareAttacked(k, !white);
    }

    static readonly int[] KnightOffsets = { -2, -1, -2, 1, -1, -2, -1, 2, 1, -2, 1, 2, 2, -1, 2, 1 };
    static readonly int[] DiagDirs = { -1, -1, -1, 1, 1, -1, 1, 1 };
    static readonly int[] OrthoDirs = { -1, 0, 1, 0, 0, -1, 0, 1 };

    public List<ChessMove> GenerateLegalMoves(bool capturesOnly = false)
    {
        var pseudo = new List<ChessMove>(48);
        bool white = WhiteToMove;
        int sign = white ? 1 : -1;

        for (int sq = 0; sq < 64; sq++)
        {
            sbyte p = Sq[sq];
            if (p == 0 || (p > 0) != white) continue;
            int r = Row(sq), c = Col(sq);
            int pt = Math.Abs(p);

            if (pt == Pawn)
            {
                int dir = white ? -1 : 1;
                int startRow = white ? 6 : 1;
                int promoRow = white ? 0 : 7;
                int nr = r + dir;
                if (nr >= 0 && nr < 8)
                {
                    // Single push
                    int fwd = nr * 8 + c;
                    if (!capturesOnly && Sq[fwd] == 0)
                    {
                        if (nr == promoRow) AddPromos(pseudo, sq, fwd);
                        else
                        {
                            pseudo.Add(new ChessMove(sq, fwd));
                            int dbl = (r + dir * 2) * 8 + c;
                            if (r == startRow && Sq[dbl] == 0) pseudo.Add(new ChessMove(sq, dbl));
                        }
                    }
                    // Captures & en passant
                    for (int dc = -1; dc <= 1; dc += 2)
                    {
                        int nc = c + dc;
                        if (nc < 0 || nc >= 8) continue;
                        int cap = nr * 8 + nc;
                        if (Sq[cap] != 0 && (Sq[cap] > 0) != white)
                        {
                            if (nr == promoRow) AddPromos(pseudo, sq, cap);
                            else pseudo.Add(new ChessMove(sq, cap));
                        }
                        else if (cap == EpSquare)
                            pseudo.Add(new ChessMove(sq, cap, ep: true));
                    }
                }
            }
            else if (pt == Knight)
            {
                var kn = KnightOffsets;
                for (int i = 0; i < 16; i += 2)
                {
                    int nr = r + kn[i], nc = c + kn[i + 1];
                    if (nr < 0 || nr >= 8 || nc < 0 || nc >= 8) continue;
                    sbyte dst = Sq[nr * 8 + nc];
                    if (dst != 0 && (dst > 0) == white) continue;
                    if (capturesOnly && dst == 0) continue;
                    pseudo.Add(new ChessMove(sq, nr * 8 + nc));
                }
            }
            else if (pt == Bishop || pt == Rook || pt == Queen)
            {
                if (pt == Bishop || pt == Queen)
                    AddSlide(pseudo, sq, r, c, white, capturesOnly, DiagDirs);
                if (pt == Rook || pt == Queen)
                    AddSlide(pseudo, sq, r, c, white, capturesOnly, OrthoDirs);
            }
            else if (pt == King)
            {
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        if (dr == 0 && dc == 0) continue;
                        int nr = r + dr, nc = c + dc;
                        if (nr < 0 || nr >= 8 || nc < 0 || nc >= 8) continue;
                        sbyte dst = Sq[nr * 8 + nc];
                        if (dst != 0 && (dst > 0) == white) continue;
                        if (capturesOnly && dst == 0) continue;
                        pseudo.Add(new ChessMove(sq, nr * 8 + nc));
                    }

                if (!capturesOnly && !IsSquareAttacked(sq, !white))
                {
                    if (white && sq == 60)
                    {
                        if ((Castling & CastleWK) != 0 && Sq[61] == 0 && Sq[62] == 0 && Sq[63] == Rook
                            && !IsSquareAttacked(61, false) && !IsSquareAttacked(62, false))
                            pseudo.Add(new ChessMove(60, 62, castle: true));
                        if ((Castling & CastleWQ) != 0 && Sq[59] == 0 && Sq[58] == 0 && Sq[57] == 0 && Sq[56] == Rook
                            && !IsSquareAttacked(59, false) && !IsSquareAttacked(58, false))
                            pseudo.Add(new ChessMove(60, 58, castle: true));
                    }
                    else if (!white && sq == 4)
                    {
                        if ((Castling & CastleBK) != 0 && Sq[5] == 0 && Sq[6] == 0 && Sq[7] == -Rook
                            && !IsSquareAttacked(5, true) && !IsSquareAttacked(6, true))
                            pseudo.Add(new ChessMove(4, 6, castle: true));
                        if ((Castling & CastleBQ) != 0 && Sq[3] == 0 && Sq[2] == 0 && Sq[1] == 0 && Sq[0] == -Rook
                            && !IsSquareAttacked(3, true) && !IsSquareAttacked(2, true))
                            pseudo.Add(new ChessMove(4, 2, castle: true));
                    }
                }
            }
        }

        var legal = new List<ChessMove>(pseudo.Count);
        foreach (var m in pseudo)
        {
            MakeInternal(m);
            bool ok = !InCheck(white);
            UnmakeInternal();
            if (ok) legal.Add(m);
        }
        return legal;
    }

    void AddPromos(List<ChessMove> list, int from, int to)
    {
        list.Add(new ChessMove(from, to, Queen));
        list.Add(new ChessMove(from, to, Rook));
        list.Add(new ChessMove(from, to, Bishop));
        list.Add(new ChessMove(from, to, Knight));
    }

    void AddSlide(List<ChessMove> list, int sq, int r, int c, bool white, bool capturesOnly, ReadOnlySpan<int> dirs)
    {
        for (int i = 0; i < dirs.Length; i += 2)
        {
            int nr = r + dirs[i], nc = c + dirs[i + 1];
            while (nr >= 0 && nr < 8 && nc >= 0 && nc < 8)
            {
                int to = nr * 8 + nc;
                sbyte dst = Sq[to];
                if (dst == 0)
                {
                    if (!capturesOnly) list.Add(new ChessMove(sq, to));
                }
                else
                {
                    if ((dst > 0) != white) list.Add(new ChessMove(sq, to));
                    break;
                }
                nr += dirs[i]; nc += dirs[i + 1];
            }
        }
    }

    void MakeInternal(ChessMove m)
    {
        sbyte moved = Sq[m.From];
        sbyte captured = m.IsEnPassant ? Sq[Row(m.From) * 8 + Col(m.To)] : Sq[m.To];

        _undo.Push(new UndoState
        {
            Move = m, Moved = moved, Captured = captured,
            Castling = Castling, EpSquare = EpSquare, HalfMove = HalfMoveClock, FullMove = FullMoveNumber,
            LastFrom = LastFrom, LastTo = LastTo, WhiteTurn = WhiteToMove
        });

        Sq[m.From] = 0;
        if (m.IsEnPassant) Sq[Row(m.From) * 8 + Col(m.To)] = 0;

        if (m.Promo != 0) Sq[m.To] = (sbyte)(moved > 0 ? m.Promo : -m.Promo);
        else Sq[m.To] = moved;

        if (m.IsCastle)
        {
            if (m.To == 62) { Sq[63] = 0; Sq[61] = Rook; }
            else if (m.To == 58) { Sq[56] = 0; Sq[59] = Rook; }
            else if (m.To == 6) { Sq[7] = 0; Sq[5] = -Rook; }
            else if (m.To == 2) { Sq[0] = 0; Sq[3] = -Rook; }
        }

        // Update castling rights
        if (m.From == 60 || m.To == 60) Castling &= ~(CastleWK | CastleWQ);
        if (m.From == 4 || m.To == 4) Castling &= ~(CastleBK | CastleBQ);
        if (m.From == 63 || m.To == 63) Castling &= ~CastleWK;
        if (m.From == 56 || m.To == 56) Castling &= ~CastleWQ;
        if (m.From == 7 || m.To == 7) Castling &= ~CastleBK;
        if (m.From == 0 || m.To == 0) Castling &= ~CastleBQ;

        // En passant target
        EpSquare = -1;
        if (Math.Abs(moved) == Pawn && Math.Abs(Row(m.To) - Row(m.From)) == 2)
            EpSquare = ((Row(m.From) + Row(m.To)) / 2) * 8 + Col(m.From);

        HalfMoveClock = (Math.Abs(moved) == Pawn || captured != 0) ? 0 : HalfMoveClock + 1;
        if (!WhiteToMove) FullMoveNumber++;
        WhiteToMove = !WhiteToMove;
        LastFrom = m.From;
        LastTo = m.To;
    }

    void UnmakeInternal()
    {
        var u = _undo.Pop();
        var m = u.Move;
        WhiteToMove = u.WhiteTurn;
        Castling = u.Castling;
        EpSquare = u.EpSquare;
        HalfMoveClock = u.HalfMove;
        FullMoveNumber = u.FullMove;
        LastFrom = u.LastFrom;
        LastTo = u.LastTo;

        Sq[m.From] = u.Moved;
        if (m.IsEnPassant)
        {
            Sq[m.To] = 0;
            Sq[Row(m.From) * 8 + Col(m.To)] = u.Captured;
        }
        else Sq[m.To] = u.Captured;

        if (m.IsCastle)
        {
            if (m.To == 62) { Sq[61] = 0; Sq[63] = Rook; }
            else if (m.To == 58) { Sq[59] = 0; Sq[56] = Rook; }
            else if (m.To == 6) { Sq[5] = 0; Sq[7] = -Rook; }
            else if (m.To == 2) { Sq[3] = 0; Sq[0] = -Rook; }
        }
    }

    /// <summary>Plays a move, records SAN notation and captured pieces.</summary>
    public string PlayMove(ChessMove m)
    {
        sbyte moved = Sq[m.From];
        sbyte cap = m.IsEnPassant ? Sq[Row(m.From) * 8 + Col(m.To)] : Sq[m.To];
        int pt = Math.Abs(moved);

        // Compute disambiguation for SAN before moving
        string san;
        if (m.IsCastle) san = Col(m.To) == 6 ? "O-O" : "O-O-O";
        else
        {
            var sb = new StringBuilder();
            if (pt != Pawn)
            {
                sb.Append(PieceLetter(pt));
                var all = GenerateLegalMoves();
                bool ambig = false, sameFile = false, sameRank = false;
                foreach (var o in all)
                {
                    if (o.From != m.From && o.To == m.To && Sq[o.From] == moved)
                    {
                        ambig = true;
                        if (Col(o.From) == Col(m.From)) sameFile = true;
                        if (Row(o.From) == Row(m.From)) sameRank = true;
                    }
                }
                if (ambig)
                {
                    if (!sameFile) sb.Append((char)('a' + Col(m.From)));
                    else if (!sameRank) sb.Append(8 - Row(m.From));
                    else sb.Append(SqName(m.From));
                }
            }
            else if (cap != 0) sb.Append((char)('a' + Col(m.From)));

            if (cap != 0) sb.Append('x');
            sb.Append(SqName(m.To));
            if (m.Promo != 0) sb.Append('=').Append(PieceLetter(m.Promo));
            san = sb.ToString();
        }

        MakeInternal(m);
        if (cap != 0)
        {
            if (moved > 0) CapturedByWhite.Add((sbyte)Math.Abs(cap));
            else CapturedByBlack.Add((sbyte)Math.Abs(cap));
        }

        var st = Status();
        if (st == GameStatus.WhiteWinsMate || st == GameStatus.BlackWinsMate) san += "#";
        else if (st == GameStatus.Check) san += "+";
        SanHistory.Add(san);
        return san;
    }

    public bool UndoMove()
    {
        if (_undo.Count == 0 || SanHistory.Count == 0) return false;
        var top = _undo.Peek();
        UnmakeInternal();
        SanHistory.RemoveAt(SanHistory.Count - 1);
        if (top.Captured != 0)
        {
            var list = top.Moved > 0 ? CapturedByWhite : CapturedByBlack;
            if (list.Count > 0) list.RemoveAt(list.Count - 1);
        }
        return true;
    }

    public GameStatus Status()
    {
        var moves = GenerateLegalMoves();
        bool chk = InCheck(WhiteToMove);
        if (moves.Count == 0)
            return chk ? (WhiteToMove ? GameStatus.BlackWinsMate : GameStatus.WhiteWinsMate) : GameStatus.DrawStalemate;
        if (HalfMoveClock >= 100) return GameStatus.Draw50Move;
        if (IsInsufficientMaterial()) return GameStatus.DrawMaterial;
        return chk ? GameStatus.Check : GameStatus.Playing;
    }

    bool IsInsufficientMaterial()
    {
        int wMin = 0, bMin = 0;
        for (int i = 0; i < 64; i++)
        {
            sbyte p = Sq[i];
            int pt = Math.Abs(p);
            if (pt == Pawn || pt == Rook || pt == Queen) return false;
            if (pt == Knight || pt == Bishop) { if (p > 0) wMin++; else bMin++; }
        }
        return wMin <= 1 && bMin <= 1;
    }

    public int MaterialAdvantageWhite()
    {
        int s = 0;
        for (int i = 0; i < 64; i++)
        {
            sbyte p = Sq[i];
            if (p == 0) continue;
            int v = Math.Abs(p) switch { 1 => 1, 2 => 3, 3 => 3, 4 => 5, 5 => 9, _ => 0 };
            s += p > 0 ? v : -v;
        }
        return s;
    }

    static char PieceLetter(int pt) => pt switch { 2 => 'N', 3 => 'B', 4 => 'R', 5 => 'Q', 6 => 'K', _ => ' ' };

    public string ExportPgn(string whiteName, string blackName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[Event \"Catur Nusantara — Buitenzorg OS\"]");
        sb.AppendLine($"[Date \"{DateTime.Now:yyyy.MM.dd}\"]");
        sb.AppendLine($"[White \"{whiteName}\"]");
        sb.AppendLine($"[Black \"{blackName}\"]");
        var st = Status();
        string res = st == GameStatus.WhiteWinsMate ? "1-0" : st == GameStatus.BlackWinsMate ? "0-1"
            : (st == GameStatus.DrawStalemate || st == GameStatus.Draw50Move || st == GameStatus.DrawMaterial) ? "1/2-1/2" : "*";
        sb.AppendLine($"[Result \"{res}\"]\n");
        for (int i = 0; i < SanHistory.Count; i++)
        {
            if (i % 2 == 0) sb.Append($"{i / 2 + 1}. ");
            sb.Append(SanHistory[i]).Append(' ');
        }
        sb.AppendLine(res);
        return sb.ToString();
    }

    // ==================== NEGAMAX ALPHA-BETA + QUIESCENCE AI ====================

    static readonly int[] PieceVal = { 0, 100, 320, 330, 500, 900, 20000 };

    static readonly int[] PstPawn = {
         0,  0,  0,  0,  0,  0,  0,  0,
        50, 50, 50, 50, 50, 50, 50, 50,
        10, 10, 20, 30, 30, 20, 10, 10,
         5,  5, 10, 27, 27, 10,  5,  5,
         0,  0,  0, 24, 24,  0,  0,  0,
         5, -5,-10,  0,  0,-10, -5,  5,
         5, 10, 10,-22,-22, 10, 10,  5,
         0,  0,  0,  0,  0,  0,  0,  0
    };
    static readonly int[] PstKnight = {
       -50,-40,-30,-30,-30,-30,-40,-50,
       -40,-20,  0,  5,  5,  0,-20,-40,
       -30,  5, 12, 16, 16, 12,  5,-30,
       -30,  5, 16, 22, 22, 16,  5,-30,
       -30,  0, 16, 22, 22, 16,  0,-30,
       -30,  5, 12, 16, 16, 12,  5,-30,
       -40,-20,  0,  0,  0,  0,-20,-40,
       -50,-40,-30,-30,-30,-30,-40,-50
    };
    static readonly int[] PstBishop = {
       -20,-10,-10,-10,-10,-10,-10,-20,
       -10,  0,  0,  0,  0,  0,  0,-10,
       -10,  0,  6, 10, 10,  6,  0,-10,
       -10,  6,  6, 10, 10,  6,  6,-10,
       -10,  0, 10, 10, 10, 10,  0,-10,
       -10, 10, 10, 10, 10, 10, 10,-10,
       -10,  5,  0,  0,  0,  0,  5,-10,
       -20,-10,-10,-10,-10,-10,-10,-20
    };
    static readonly int[] PstKing = {
       -30,-40,-40,-50,-50,-40,-40,-30,
       -30,-40,-40,-50,-50,-40,-40,-30,
       -30,-40,-40,-50,-50,-40,-40,-30,
       -30,-40,-40,-50,-50,-40,-40,-30,
       -20,-30,-30,-40,-40,-30,-30,-20,
       -10,-20,-20,-20,-20,-20,-20,-10,
        20, 20,  0,  0,  0,  0, 20, 20,
        20, 30, 10,  0,  0, 10, 30, 20
    };

    int Evaluate()
    {
        int score = 0;
        for (int sq = 0; sq < 64; sq++)
        {
            sbyte p = Sq[sq];
            if (p == 0) continue;
            bool w = p > 0;
            int pt = Math.Abs(p);
            int pstSq = w ? sq : (7 - Row(sq)) * 8 + Col(sq);
            int pst = pt switch
            {
                1 => PstPawn[pstSq],
                2 => PstKnight[pstSq],
                3 => PstBishop[pstSq],
                6 => PstKing[pstSq],
                _ => 0
            };
            int v = PieceVal[pt] + pst;
            score += w ? v : -v;
        }
        return WhiteToMove ? score : -score;
    }

    int MoveScore(ChessMove m)
    {
        int s = 0;
        sbyte cap = Sq[m.To];
        if (cap != 0) s += 10 * PieceVal[Math.Abs(cap)] - PieceVal[Math.Abs(Sq[m.From])];
        if (m.Promo != 0) s += PieceVal[m.Promo];
        if (m.IsCastle) s += 60;
        return s;
    }

    int Quiesce(int alpha, int beta, int qDepth)
    {
        int stand = Evaluate();
        if (stand >= beta) return beta;
        if (stand > alpha) alpha = stand;
        if (qDepth <= 0) return alpha;

        var caps = GenerateLegalMoves(capturesOnly: true);
        caps.Sort((a, b) => MoveScore(b).CompareTo(MoveScore(a)));
        foreach (var m in caps)
        {
            MakeInternal(m);
            int sc = -Quiesce(-beta, -alpha, qDepth - 1);
            UnmakeInternal();
            if (sc >= beta) return beta;
            if (sc > alpha) alpha = sc;
        }
        return alpha;
    }

    int Search(int depth, int alpha, int beta, int ply)
    {
        var moves = GenerateLegalMoves();
        if (moves.Count == 0)
            return InCheck(WhiteToMove) ? -50000 + ply : 0;
        if (depth <= 0)
            return Quiesce(alpha, beta, 3);

        moves.Sort((a, b) => MoveScore(b).CompareTo(MoveScore(a)));
        foreach (var m in moves)
        {
            MakeInternal(m);
            int sc = -Search(depth - 1, -beta, -alpha, ply + 1);
            UnmakeInternal();
            if (sc >= beta) return beta;
            if (sc > alpha) alpha = sc;
        }
        return alpha;
    }

    static readonly Random _rng = new(20261227);

    /// <summary>Finds best move at AI level 1..4 (depth 1..3/4 with quiescence).</summary>
    public ChessMove? FindBestMove(int level)
    {
        var moves = GenerateLegalMoves();
        if (moves.Count == 0) return null;
        if (moves.Count == 1) return moves[0];

        int depth = level switch { 1 => 1, 2 => 2, 3 => 2, _ => 3 };
        moves.Sort((a, b) => MoveScore(b).CompareTo(MoveScore(a)));

        ChessMove best = moves[0];
        int bestScore = -100000;
        int alpha = -100000, beta = 100000;

        foreach (var m in moves)
        {
            MakeInternal(m);
            int sc = -Search(depth - 1, -beta, -alpha, 1);
            UnmakeInternal();
            if (level == 1) sc += _rng.Next(-70, 70);
            else if (level == 2) sc += _rng.Next(-16, 16);

            if (sc > bestScore)
            {
                bestScore = sc;
                best = m;
            }
            if (sc > alpha) alpha = sc;
        }
        return best;
    }

    // ==================== 12 CURATED TACTICAL PUZZLES ====================
    public static readonly ChessPuzzle[] Puzzles =
    {
        new() { Id = "p01", TitleId = "Skakmat Baris Belakang", TitleEn = "Back-Rank Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "6k1/5ppp/8/8/8/8/5PPP/3R2K1 w - - 0 1" },
        new() { Id = "p02", TitleId = "Skakmat Pelajar (Scholar)", TitleEn = "Scholar's Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "r1bqkbnr/pppp1ppp/2n5/4p2Q/2B1P3/8/PPPP1PPP/RNB1K1NR w KQkq - 4 4" },
        new() { Id = "p03", TitleId = "Skakmat Tercekik (Smothered)", TitleEn = "Smothered Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "6rk/5Npp/8/8/8/8/6PP/6K1 w - - 0 1" },
        new() { Id = "p04", TitleId = "Skakmat Arab (Arabian)", TitleEn = "Arabian Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "7k/5N2/6K1/8/8/8/8/6R1 w - - 0 1" },
        new() { Id = "p05", TitleId = "Ciuman Maut Menteri", TitleEn = "Queen's Kiss Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "5rk1/5ppp/8/6Q1/8/8/5PPP/6K1 w - - 0 1" },
        new() { Id = "p06", TitleId = "Serangan Benteng & Gajah", TitleEn = "Rook & Bishop Battery", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "5rk1/5p1p/8/8/8/2B5/5PPP/3R2K1 w - - 0 1" },
        new() { Id = "p07", TitleId = "Skakmat Opera Morphy", TitleEn = "Morphy's Opera Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "4kb1r/p2n1ppp/4q3/4p1B1/4P3/1Q6/PPP2PPP/2KR4 w k - 1 16" },
        new() { Id = "p08", TitleId = "Garpu Kuda Kerajaan", TitleEn = "Royal Corner Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "5rkr/5ppp/7N/8/8/8/5PPP/3R2K1 w - - 0 1" },
        new() { Id = "p09", TitleId = "Diagonal Mematikan", TitleEn = "Deadly Diagonal", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "r1b2rk1/ppppqppp/2n5/8/2B5/5Q2/PPPP1PPP/RNB1K2R w KQ - 0 1" },
        new() { Id = "p10", TitleId = "Benteng Kembar di Baris 7", TitleEn = "Twin Rooks on 7th", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "3k4/1R6/3K4/8/8/8/8/R7 w - - 0 1" },
        new() { Id = "p11", TitleId = "Skakmat Promosi Pion", TitleEn = "Promotion Mate", GoalId = "Putih jalan, skakmat 1 langkah", GoalEn = "White to move, Mate in 1", Fen = "6k1/4Pppp/6K1/8/8/8/8/8 w - - 0 1" },
        new() { Id = "p12", TitleId = "Jebakan Hitam (Fool's Mate)", TitleEn = "Black's Fool's Mate", GoalId = "Hitam jalan, skakmat 1 langkah", GoalEn = "Black to move, Mate in 1", Fen = "rnbqkbnr/pppp1ppp/8/4p3/6P1/5P2/PPPPP2P/RNBQKBNR b KQkq - 0 2" },
    };
}
