using System;
using System.Collections.Generic;
using System.Text;

namespace HolonTerm.Core
{
    /// <summary>Interprets the main VT100 / xterm sequences and updates the screen.</summary>
    public sealed class Terminal
    {
        public int Cols { get; private set; }
        public int Rows { get; private set; }

        const int HistoryLimit = 5000;
        readonly List<Cell[]> history = new List<Cell[]>();
        public int HistoryCount => history.Count;
        /// <summary>Lines sent to history so far. Used to keep the view position fixed.</summary>
        public long HistoryPushed { get; private set; }
        public bool AlternateScreen => Screen == alt;

        /// <summary>The cell at (x, y) when viewing offset lines back in history.</summary>
        public Cell ViewCell(int x, int y, int offset)
        {
            int row = y - offset;
            if (row >= 0) return Screen[x, row];
            var line = history[history.Count + row];
            return x < line.Length ? line[x] : new Cell { Ch = ' ', Style = Style.Plain };
        }
        /// <summary>Line number of row y in a view scrolled offset lines back.</summary>
        public long LineId(int y, int offset) => HistoryPushed + y - offset;

        /// <summary>The line with that number. Null for discarded lines and lines outside the screen.</summary>
        public Cell[] Line(long id)
        {
            long index = id - (HistoryPushed - history.Count);
            if (index < 0 || index >= history.Count + Rows) return null;
            // A full-screen application's display is not connected to the normal screen's history
            if (index < history.Count) return AlternateScreen ? null : history[(int)index];
            return Screen.Line((int)index - history.Count);
        }
        public Screen Screen { get; private set; }
        public int CursorX { get; private set; }
        public int CursorY { get; private set; }
        public bool CursorVisible { get; private set; } = true;
        public bool ApplicationCursorKeys { get; private set; }
        public bool BracketedPaste { get; private set; }
        public int Version { get; private set; }

        /// <summary>Replies from the terminal to the shell.</summary>
        public event Action<string> Reply;

        /// <summary>Contents of an OSC (without ESC ] and the terminator).</summary>
        public event Action<string> Osc;

        readonly StringBuilder osc = new StringBuilder();

        readonly Screen main, alt;
        Style style = Style.Plain;
        int top, bottom;
        bool wrapPending, autoWrap = true;
        (int x, int y, Style style) savedMain, savedAlt;

        enum State { Ground, Escape, EscapeIntermediate, Csi, Osc, OscEscape }
        State state;
        readonly StringBuilder csi = new StringBuilder();
        readonly Decoder utf8 = new UTF8Encoding(false, false).GetDecoder();
        char[] chars = new char[4096];
        char highSurrogate;

        public Terminal(int cols, int rows)
        {
            Cols = cols;
            Rows = rows;
            main = new Screen(cols, rows);
            alt = new Screen(cols, rows);
            Screen = main;
            bottom = rows - 1;
            savedMain = savedAlt = (0, 0, Style.Plain);
        }

        void PushHistory(Cell[] line)
        {
            history.Add(line);
            HistoryPushed++;
            // Discard in bulk so the list is not compacted on every line
            if (history.Count > HistoryLimit + 500) history.RemoveRange(0, history.Count - HistoryLimit);
        }

        /// <summary>Lines that overflow the top of the normal screen are kept in history.</summary>
        void ScrollUp(int n)
        {
            if (Screen == main && top == 0)
                for (int y = 0; y < Math.Min(n, bottom + 1); y++) PushHistory(main.Line(y));
            Screen.Scroll(top, bottom, n, style);
        }

        public void Resize(int cols, int rows)
        {
            if (cols == Cols && rows == Rows) return;
            bool onAlt = Screen == alt;
            int mainY = onAlt ? savedMain.y : CursorY;

            // When shrinking, push lines above into history so the cursor line stays; when growing, pull them back
            int drop = Math.Max(0, mainY - (rows - 1));
            for (int y = 0; y < drop; y++) PushHistory(main.Line(y));
            int pull = drop == 0 ? Math.Max(0, Math.Min(rows - Rows, history.Count)) : 0;
            var restored = history.GetRange(history.Count - pull, pull);
            history.RemoveRange(history.Count - pull, pull);
            HistoryPushed -= pull;

            main.Resize(cols, rows, drop, restored);
            alt.Resize(cols, rows, 0, new List<Cell[]>());

            int shift = pull - drop;
            savedMain.y = Math.Max(0, savedMain.y + shift);
            Cols = cols;
            Rows = rows;
            top = 0;
            bottom = rows - 1;
            MoveTo(CursorX, onAlt ? CursorY : CursorY + shift);
            Version++;
        }

        public void Feed(byte[] data, int length)
        {
            if (chars.Length < length + 4) chars = new char[length + 4];
            int n = utf8.GetChars(data, 0, length, chars, 0);
            for (int i = 0; i < n; i++)
            {
                char c = chars[i];
                if (char.IsHighSurrogate(c)) { highSurrogate = c; continue; }
                int cp = c;
                if (char.IsLowSurrogate(c))
                {
                    if (highSurrogate == 0) continue;
                    cp = char.ConvertToUtf32(highSurrogate, c);
                }
                highSurrogate = '\0';
                Process(cp);
            }
            Version++;
        }

        void Process(int c)
        {
            if (state == State.Osc || state == State.OscEscape)
            {
                if (c == 7 || (state == State.OscEscape && c == '\\'))
                {
                    state = State.Ground;
                    Osc?.Invoke(osc.ToString());
                }
                else if (c == 27) state = State.OscEscape;
                else
                {
                    state = State.Osc;
                    if (osc.Length < 65536) osc.Append(char.ConvertFromUtf32(c));
                }
                return;
            }
            if (c == 27) { state = State.Escape; return; }
            if (c < 32) { Control(c); return; }
            if (c == 127) return;

            switch (state)
            {
                case State.Ground: Print(c); break;
                case State.Escape: Escape(c); break;
                case State.EscapeIntermediate: if (c >= 0x30) state = State.Ground; break;
                case State.Csi:
                    if (c >= 0x40 && c <= 0x7e) { state = State.Ground; Csi((char)c); }
                    else if (csi.Length < 256) csi.Append((char)c);
                    break;
            }
        }

        void Control(int c)
        {
            switch (c)
            {
                case 8: if (CursorX > 0) CursorX--; wrapPending = false; break;
                case 9: CursorX = Math.Min(Cols - 1, (CursorX / 8 + 1) * 8); break;
                case 10: case 11: case 12: LineFeed(); break;
                case 13: CursorX = 0; wrapPending = false; break;
            }
        }

        void Escape(int c)
        {
            state = State.Ground;
            switch (c)
            {
                case '[': state = State.Csi; csi.Clear(); break;
                case ']': state = State.Osc; osc.Clear(); break;
                case '(': case ')': case '#': state = State.EscapeIntermediate; break;
                case '7': SaveCursor(); break;
                case '8': RestoreCursor(); break;
                case 'D': LineFeed(); break;
                case 'E': CursorX = 0; LineFeed(); break;
                case 'M':
                    if (CursorY == top) Screen.Scroll(top, bottom, -1, style);
                    else if (CursorY > 0) CursorY--;
                    wrapPending = false;
                    break;
                case 'c': Reset(); break;
            }
        }

        void Print(int c)
        {
            int width = CharWidth.Of(c);
            if (width == 0) return;
            if (wrapPending || (width == 2 && CursorX == Cols - 1 && autoWrap))
            {
                // Remember where the line wrapped so that copying can join it again
                int last = wrapPending ? CursorX : CursorX - 1;
                if (last >= 0)
                {
                    var cell = Screen[last, CursorY];
                    cell.Style.Flags |= CellFlags.Wrapped;
                    Screen[last, CursorY] = cell;
                }
                CursorX = 0;
                LineFeed();
            }
            if (CursorX + width > Cols) CursorX = Cols - width;

            // Overwriting half of a wide character also erases the other half
            if (Screen[CursorX, CursorY].Ch == Cell.Continuation && CursorX > 0)
                Screen.Erase(CursorY, CursorX - 1, CursorX, style);
            int end = CursorX + width;
            if (end < Cols && Screen[end, CursorY].Ch == Cell.Continuation)
                Screen.Erase(CursorY, end, end + 1, style);

            Screen[CursorX, CursorY] = new Cell { Ch = c, Style = style };
            if (width == 2) Screen[CursorX + 1, CursorY] = new Cell { Ch = Cell.Continuation, Style = style };

            if (end >= Cols) { CursorX = Cols - 1; wrapPending = autoWrap; }
            else CursorX = end;
        }

        void LineFeed()
        {
            wrapPending = false;
            if (CursorY == bottom) ScrollUp(1);
            else if (CursorY < Rows - 1) CursorY++;
        }

        void MoveTo(int x, int y)
        {
            CursorX = Math.Max(0, Math.Min(Cols - 1, x));
            CursorY = Math.Max(0, Math.Min(Rows - 1, y));
            wrapPending = false;
        }

        void Csi(char final)
        {
            var body = csi.ToString();
            char prefix = '\0';
            if (body.Length > 0 && body[0] >= '<' && body[0] <= '?') { prefix = body[0]; body = body.Substring(1); }
            // Sequences with intermediate bytes (cursor shape and the like) are not handled
            foreach (var ch in body) if (ch < '0' || ch > ';') return;

            var p = new List<int>();
            foreach (var s in body.Split(';', ':')) p.Add(int.TryParse(s, out var v) ? Math.Min(v, 9999) : 0);
            int Arg(int i, int def) => i < p.Count && p[i] > 0 ? p[i] : def;

            if (prefix == '?')
            {
                if (final == 'h' || final == 'l') foreach (var mode in p) SetMode(mode, final == 'h');
                return;
            }
            if (prefix == '>')
            {
                if (final == 'c') Reply?.Invoke("\x1b[>0;0;0c");
                return;
            }
            if (prefix != '\0') return;

            int n = Arg(0, 1);
            switch (final)
            {
                case 'A': MoveTo(CursorX, Math.Max(CursorY - n, CursorY >= top ? top : 0)); break;
                case 'B': case 'e': MoveTo(CursorX, Math.Min(CursorY + n, CursorY <= bottom ? bottom : Rows - 1)); break;
                case 'C': case 'a': MoveTo(CursorX + n, CursorY); break;
                case 'D': MoveTo(CursorX - n, CursorY); break;
                case 'E': MoveTo(0, CursorY + n); break;
                case 'F': MoveTo(0, CursorY - n); break;
                case 'G': case '`': MoveTo(n - 1, CursorY); break;
                case 'd': MoveTo(CursorX, n - 1); break;
                case 'H': case 'f': MoveTo(Arg(1, 1) - 1, n - 1); break;
                case 'J': EraseDisplay(Arg(0, 0)); break;
                case 'K': EraseLine(Arg(0, 0)); break;
                case 'L': if (CursorY >= top && CursorY <= bottom) Screen.Scroll(CursorY, bottom, -n, style); break;
                case 'M': if (CursorY >= top && CursorY <= bottom) Screen.Scroll(CursorY, bottom, n, style); break;
                case '@': Screen.ShiftChars(CursorY, CursorX, n, style); break;
                case 'P': Screen.ShiftChars(CursorY, CursorX, -n, style); break;
                case 'X': Screen.Erase(CursorY, CursorX, CursorX + n, style); break;
                case 'S': ScrollUp(n); break;
                case 'T': Screen.Scroll(top, bottom, -n, style); break;
                case 'm': Sgr(p); break;
                case 'n':
                    if (p[0] == 5) Reply?.Invoke("\x1b[0n");
                    else if (p[0] == 6) Reply?.Invoke($"\x1b[{CursorY + 1};{CursorX + 1}R");
                    break;
                case 'c': Reply?.Invoke("\x1b[?1;2c"); break;
                case 'r':
                    int t = Arg(0, 1) - 1, b = Math.Min(Arg(1, Rows), Rows) - 1;
                    if (t < b) { top = t; bottom = b; MoveTo(0, 0); }
                    break;
                case 's': SaveCursor(); break;
                case 'u': RestoreCursor(); break;
            }
        }

        void EraseDisplay(int mode)
        {
            if (mode == 0) { EraseLine(0); for (int y = CursorY + 1; y < Rows; y++) Screen.Erase(y, 0, Cols, style); }
            else if (mode == 1) { EraseLine(1); for (int y = 0; y < CursorY; y++) Screen.Erase(y, 0, Cols, style); }
            else if (mode == 2) for (int y = 0; y < Rows; y++) Screen.Erase(y, 0, Cols, style);
            else if (mode == 3) history.Clear();
        }

        void EraseLine(int mode)
        {
            wrapPending = false;
            if (mode == 0) Screen.Erase(CursorY, CursorX, Cols, style);
            else if (mode == 1) Screen.Erase(CursorY, 0, CursorX + 1, style);
            else if (mode == 2) Screen.Erase(CursorY, 0, Cols, style);
        }

        void SetMode(int mode, bool on)
        {
            switch (mode)
            {
                case 1: ApplicationCursorKeys = on; break;
                case 7: autoWrap = on; break;
                case 25: CursorVisible = on; break;
                case 2004: BracketedPaste = on; break;
                case 47: case 1047: case 1049:
                    if (on == (Screen == alt)) break;
                    if (on)
                    {
                        if (mode == 1049) SaveCursor();
                        Screen = alt;
                        for (int y = 0; y < Rows; y++) alt.Erase(y, 0, Cols, Style.Plain);
                    }
                    else
                    {
                        Screen = main;
                        if (mode == 1049) RestoreCursor();
                    }
                    top = 0; bottom = Rows - 1;
                    break;
            }
        }

        void Sgr(List<int> p)
        {
            for (int i = 0; i < p.Count; i++)
            {
                int v = p[i];
                if (v == 0) style = Style.Plain;
                else if (v == 1) style.Flags |= CellFlags.Bold;
                else if (v == 4) style.Flags |= CellFlags.Underline;
                else if (v == 7) style.Flags |= CellFlags.Inverse;
                else if (v == 22) style.Flags &= ~CellFlags.Bold;
                else if (v == 24) style.Flags &= ~CellFlags.Underline;
                else if (v == 27) style.Flags &= ~CellFlags.Inverse;
                else if (v >= 30 && v <= 37) style.Fg = v - 30;
                else if (v >= 40 && v <= 47) style.Bg = v - 40;
                else if (v >= 90 && v <= 97) style.Fg = v - 90 + 8;
                else if (v >= 100 && v <= 107) style.Bg = v - 100 + 8;
                else if (v == 39) style.Fg = Style.Default;
                else if (v == 49) style.Bg = Style.Default;
                else if (v == 38 || v == 48)
                {
                    int color;
                    if (i + 2 < p.Count && p[i + 1] == 5) { color = p[i + 2] & 255; i += 2; }
                    else if (i + 4 < p.Count && p[i + 1] == 2)
                    {
                        color = Style.RgbFlag | (p[i + 2] & 255) << 16 | (p[i + 3] & 255) << 8 | (p[i + 4] & 255);
                        i += 4;
                    }
                    else break;
                    if (v == 38) style.Fg = color; else style.Bg = color;
                }
            }
        }

        void SaveCursor()
        {
            if (Screen == main) savedMain = (CursorX, CursorY, style);
            else savedAlt = (CursorX, CursorY, style);
        }

        void RestoreCursor()
        {
            var s = Screen == main ? savedMain : savedAlt;
            style = s.style;
            MoveTo(s.x, s.y);
        }

        void Reset()
        {
            style = Style.Plain;
            Screen = main;
            top = 0; bottom = Rows - 1;
            autoWrap = CursorVisible = true;
            ApplicationCursorKeys = BracketedPaste = false;
            MoveTo(0, 0);
            EraseDisplay(2);
        }
    }
}
