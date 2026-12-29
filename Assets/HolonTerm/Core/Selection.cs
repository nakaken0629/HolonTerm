using System;
using System.Text;

namespace HolonTerm.Core
{
    /// <summary>A character position. Line numbers include history, so they stay put when the screen scrolls.</summary>
    public struct TextPosition
    {
        public long Line;
        public int Col;
        public TextPosition(long line, int col) { Line = line; Col = col; }
        public int CompareTo(TextPosition o) => Line != o.Line ? Line.CompareTo(o.Line) : Col.CompareTo(o.Col);
    }

    public enum SelectionUnit { Character, Word, Line }

    public sealed class Selection
    {
        // Word delimiters. / . : and the like are left out so that paths and URLs are one word
        const string Delimiters = " \"'`()[]{}<>|;,「」『』（）【】、。";

        readonly Terminal terminal;
        readonly SelectionUnit unit;
        readonly TextPosition anchor;
        TextPosition head;

        /// <summary>Something is selected. For character selection, false until the pointer leaves where it was pressed.</summary>
        public bool Active { get; private set; }
        /// <summary>First and last position (the last character is included).</summary>
        public TextPosition Start { get; private set; }
        public TextPosition End { get; private set; }

        public Selection(Terminal terminal, TextPosition at, SelectionUnit unit)
        {
            this.terminal = terminal;
            this.unit = unit;
            anchor = head = at;
            Active = unit != SelectionUnit.Character;
            Update();
        }

        /// <summary>True if the range changed.</summary>
        public bool Extend(TextPosition to)
        {
            if (to.CompareTo(head) == 0) return false;
            head = to;
            Active = true;
            Update();
            return true;
        }

        public bool Contains(long line, int col)
        {
            if (!Active) return false;
            var p = new TextPosition(line, col);
            return p.CompareTo(Start) >= 0 && p.CompareTo(End) <= 0;
        }

        void Update()
        {
            bool forward = anchor.CompareTo(head) <= 0;
            var from = forward ? anchor : head;
            var to = forward ? head : anchor;

            // Select both halves of a wide character together
            if (IsContinuation(from)) from.Col--;
            if (IsContinuation(new TextPosition(to.Line, to.Col + 1))) to.Col++;

            if (unit == SelectionUnit.Word)
            {
                while (IsWord(from) && Previous(from) is TextPosition p && IsWord(p)) from = p;
                while (IsWord(to) && Next(to) is TextPosition n && IsWord(n)) to = n;
            }
            else if (unit == SelectionUnit.Line)
            {
                while (terminal.Line(from.Line - 1) is Cell[] above && WrapColumn(above) >= 0) from.Line--;
                while (terminal.Line(to.Line) is Cell[] line && WrapColumn(line) >= 0 && terminal.Line(to.Line + 1) != null) to.Line++;
                from.Col = 0;
                to.Col = terminal.Cols - 1;
            }
            Start = from;
            End = to;
        }

        int CharAt(TextPosition p)
        {
            var line = terminal.Line(p.Line);
            return line != null && p.Col >= 0 && p.Col < line.Length ? line[p.Col].Ch : ' ';
        }

        bool IsContinuation(TextPosition p) => p.Col > 0 && p.Col < terminal.Cols && CharAt(p) == Cell.Continuation;

        bool IsWord(TextPosition p)
        {
            if (IsContinuation(p)) p.Col--;
            int c = CharAt(p);
            return c > 0xffff || Delimiters.IndexOf((char)c) < 0;
        }

        /// <summary>If the line wraps onto the next one, its last column. Otherwise -1.</summary>
        int WrapColumn(Cell[] line)
        {
            for (int x = Math.Min(line.Length, terminal.Cols) - 1; x >= 0; x--)
                if ((line[x].Style.Flags & CellFlags.Wrapped) != 0) return x;
            return -1;
        }

        TextPosition? Previous(TextPosition p)
        {
            if (p.Col > 0) return new TextPosition(p.Line, p.Col - 1);
            var above = terminal.Line(p.Line - 1);
            int wrap = above == null ? -1 : WrapColumn(above);
            return wrap < 0 ? (TextPosition?)null : new TextPosition(p.Line - 1, wrap);
        }

        TextPosition? Next(TextPosition p)
        {
            var line = terminal.Line(p.Line);
            if (line != null && WrapColumn(line) == p.Col) return new TextPosition(p.Line + 1, 0);
            return p.Col < terminal.Cols - 1 ? new TextPosition(p.Line, p.Col + 1) : (TextPosition?)null;
        }

        /// <summary>The text to copy. Wrapped lines are joined and trailing spaces are removed.</summary>
        public string Text()
        {
            if (!Active) return "";
            var text = new StringBuilder();
            for (long y = Start.Line; y <= End.Line; y++)
            {
                var line = terminal.Line(y);
                if (line == null) continue;
                int from = y == Start.Line ? Start.Col : 0;
                int to = y == End.Line ? End.Col : terminal.Cols - 1;
                int wrap = WrapColumn(line);
                bool continues = wrap >= 0 && wrap <= to;
                if (continues) to = wrap;

                int begin = text.Length;
                for (int x = from; x <= to; x++)
                {
                    int c = x < line.Length ? line[x].Ch : ' ';
                    if (c != Cell.Continuation) text.Append(char.ConvertFromUtf32(c));
                }
                if (continues) continue;
                if (to == terminal.Cols - 1)
                    while (text.Length > begin && text[text.Length - 1] == ' ') text.Length--;
                if (y < End.Line) text.Append('\n');
            }
            return text.ToString();
        }
    }
}
