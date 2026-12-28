using System.Text;
using Holoterm.Core;
using UnityEngine;

namespace Holoterm
{
    /// <summary>空間に浮かぶターミナル 1 枚。メッシュの単位はピクセルで、原点は中央。</summary>
    public sealed class TerminalWindow : MonoBehaviour
    {
        const int FontSize = 28;
        const float Padding = 18;
        const float TitleHeight = 40;

        Terminal terminal;
        PtySession pty;
        Font font;
        MeshLayer back, text;
        float cellWidth, cellHeight;
        int drawnVersion = -1;
        bool dirty = true, cursorBlinkOn = true;
        readonly byte[] buffer = new byte[16384];

        public Vector2 PixelSize { get; private set; }
        public bool Exited { get; private set; }

        public void Open(int cols, int rows)
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Hiragino Sans" }, FontSize);
            font.RequestCharactersInTexture("M", FontSize);
            font.GetCharacterInfo('M', out var m, FontSize);
            cellWidth = m.advance;
            cellHeight = Mathf.Round(FontSize * 1.25f);
            PixelSize = new Vector2(cols * cellWidth + Padding * 2, rows * cellHeight + Padding * 2 + TitleHeight);
            Font.textureRebuilt += OnFontRebuilt;

            var flat = new Material(Resources.Load<Shader>("HolotermVertexColor"));
            back = new MeshLayer(transform, "Back", flat, 0);
            text = new MeshLayer(transform, "Text", font.material, 1);

            BuildHologram();

            terminal = new Terminal(cols, rows);
            terminal.Reply += Send;
            pty = PtySession.StartLoginShell(cols, rows);
        }

        public void Send(string s) => pty.Write(Encoding.UTF8.GetBytes(s));

        void OnFontRebuilt(Font f)
        {
            if (f == font) dirty = true;
        }

        void Update()
        {
            if (Exited) return;
            // 大量出力で描画が止まらないよう、1 フレームの読み込み量を制限する
            for (int i = 0; i < 64; i++)
            {
                int n = pty.Read(buffer);
                if (n < 0) { Exited = true; return; }
                if (n == 0) break;
                terminal.Feed(buffer, n);
            }
            bool blink = Time.unscaledTime % 1f < 0.6f;
            if (dirty || blink != cursorBlinkOn || terminal.Version != drawnVersion)
            {
                cursorBlinkOn = blink;
                Redraw();
            }
        }

        void Redraw()
        {
            dirty = false;
            drawnVersion = terminal.Version;
            var screen = terminal.Screen;

            var request = new StringBuilder("holoterm");
            for (int y = 0; y < terminal.Rows; y++)
                for (int x = 0; x < terminal.Cols; x++)
                {
                    int ch = screen[x, y].Ch;
                    if (ch > ' ' && ch <= 0xffff) request.Append((char)ch);
                }
            font.RequestCharactersInTexture(request.ToString(), FontSize);

            back.Clear();
            text.Clear();
            float left = -PixelSize.x / 2, top = PixelSize.y / 2;
            DrawFrame(left, top);

            float originX = left + Padding, originY = top - TitleHeight - Padding;
            for (int y = 0; y < terminal.Rows; y++)
                for (int x = 0; x < terminal.Cols; x++)
                {
                    var cell = screen[x, y];
                    var style = cell.Style;
                    bool cursor = terminal.CursorVisible && cursorBlinkOn && x == terminal.CursorX && y == terminal.CursorY;
                    var fg = Palette.Resolve(style.Fg, Palette.Foreground);
                    var bg = Palette.Resolve(style.Bg, Palette.Background);
                    bool inverse = (style.Flags & CellFlags.Inverse) != 0;
                    if (inverse) { var t = fg; fg = bg; bg = t; fg.a = 255; bg.a = 255; }
                    if (cursor) { fg = new Color32(0, 10, 20, 255); bg = Palette.Accent; }

                    float x0 = originX + x * cellWidth, y1 = originY - y * cellHeight, y0 = y1 - cellHeight;
                    if (cursor || inverse || style.Bg != Style.Default) back.Rect(x0, y0, x0 + cellWidth, y1, bg);
                    if ((style.Flags & CellFlags.Underline) != 0) back.Rect(x0, y0 + 2, x0 + cellWidth, y0 + 4, fg);
                    if (cell.Ch > ' ') Glyph(cell.Ch, x0, y1 - FontSize * 0.98f, fg);
                }

            float tx = left + Padding;
            foreach (var c in "holoterm") { Glyph(c, tx, top - TitleHeight + 10, Palette.Accent); tx += cellWidth; }

            back.Apply();
            text.Apply();
        }

        void DrawFrame(float left, float top)
        {
            float right = -left, bottom = -top;
            var glow = Palette.Accent;
            glow.a = 40;
            back.Rect(left - 8, bottom - 8, right + 8, top + 8, new Color32(glow.r, glow.g, glow.b, 14));
            back.Rect(left - 4, bottom - 4, right + 4, top + 4, glow);
            back.Rect(left, bottom, right, top, Palette.Background);
            var line = Palette.Accent;
            back.Rect(left, top - 2, right, top, line);
            back.Rect(left, bottom, right, bottom + 2, line);
            back.Rect(left, bottom, left + 2, top, line);
            back.Rect(right - 2, bottom, right, top, line);
            back.Rect(left, top - TitleHeight, right, top - TitleHeight + 1, line);
        }

        /// <summary>本体の前後に置く飾り。奥行きの差で、傾いたときに立体に見える。</summary>
        void BuildHologram()
        {
            var glow = new Material(Resources.Load<Shader>("HolotermGlow"));
            var layer = new MeshLayer(transform, "Hologram", glow, 2);
            float x = PixelSize.x / 2, y = PixelSize.y / 2;

            var bright = new Color32(0, 240, 255, 230);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sy in new[] { -1f, 1f })
                {
                    float cx = sx * (x + 16), cy = sy * (y + 16);
                    Bar(layer, cx, cy, cx - sx * 54, cy - sy * 4, -40, bright);
                    Bar(layer, cx, cy, cx - sx * 4, cy - sy * 54, -40, bright);
                }

            var dim = new Color32(190, 60, 255, 90);
            float bx = x + 26, by = y + 26;
            Bar(layer, -bx, by - 2, bx, by, 70, dim);
            Bar(layer, -bx, -by, bx, -by + 2, 70, dim);
            Bar(layer, -bx, -by, -bx + 2, by, 70, dim);
            Bar(layer, bx - 2, -by, bx, by, 70, dim);
            layer.Apply();
        }

        static void Bar(MeshLayer layer, float x0, float y0, float x1, float y1, float z, Color32 color) =>
            layer.Gradient(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1), Mathf.Max(y0, y1), z, color, color);

        void Glyph(int code, float x, float baseline, Color32 color)
        {
            // 動的フォントは BMP 外の文字を扱えない
            char c = code <= 0xffff ? (char)code : '?';
            if (!font.GetCharacterInfo(c, out var g, FontSize)) return;
            text.Quad(
                new Vector3(x + g.minX, baseline + g.minY), new Vector3(x + g.minX, baseline + g.maxY),
                new Vector3(x + g.maxX, baseline + g.maxY), new Vector3(x + g.maxX, baseline + g.minY),
                g.uvBottomLeft, g.uvTopLeft, g.uvTopRight, g.uvBottomRight, color);
        }

        public void HandleKey(Event e)
        {
            if (Exited || e.type != EventType.KeyDown) return;

            if (e.command)
            {
                if (e.keyCode == KeyCode.V) Paste(GUIUtility.systemCopyBuffer);
                return;
            }

            var seq = Special(e.keyCode, e.shift);
            if (seq != null) Send(seq);
            else if (e.control)
            {
                if (e.keyCode >= KeyCode.A && e.keyCode <= KeyCode.Z) Send(((char)(e.keyCode - KeyCode.A + 1)).ToString());
                else if (e.keyCode == KeyCode.Space) Send("\0");
                else if (e.keyCode == KeyCode.LeftBracket) Send("\x1b");
                else if (e.keyCode == KeyCode.Backslash) Send("\x1c");
                else if (e.keyCode == KeyCode.RightBracket) Send("\x1d");
            }
            else
            {
                char c = e.character;
                // 制御文字と macOS のファンクションキー領域は keyCode 側で処理済み
                if (c >= ' ' && c != 127 && (c < 0xf700 || c > 0xf8ff)) Send(c.ToString());
            }
        }

        string Special(KeyCode key, bool shift)
        {
            string Cursor(char c) => (terminal.ApplicationCursorKeys ? "\x1bO" : "\x1b[") + c;
            switch (key)
            {
                case KeyCode.Return: case KeyCode.KeypadEnter: return "\r";
                case KeyCode.Backspace: return "\x7f";
                case KeyCode.Tab: return shift ? "\x1b[Z" : "\t";
                case KeyCode.Escape: return "\x1b";
                case KeyCode.UpArrow: return Cursor('A');
                case KeyCode.DownArrow: return Cursor('B');
                case KeyCode.RightArrow: return Cursor('C');
                case KeyCode.LeftArrow: return Cursor('D');
                case KeyCode.Home: return Cursor('H');
                case KeyCode.End: return Cursor('F');
                case KeyCode.Delete: return "\x1b[3~";
                case KeyCode.PageUp: return "\x1b[5~";
                case KeyCode.PageDown: return "\x1b[6~";
                default: return null;
            }
        }

        void Paste(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            s = s.Replace("\r\n", "\r").Replace('\n', '\r');
            // 貼り付け内容で bracketed paste を抜けられないよう ESC を除く
            if (terminal.BracketedPaste) s = "\x1b[200~" + s.Replace("\x1b", "") + "\x1b[201~";
            Send(s);
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            pty?.Dispose();
        }
    }
}
