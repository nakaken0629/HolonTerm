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
        MeshLayer back, text, hologram;
        Material flat, glow;
        string title;
        float openness;        // 0: 閉じている / 1: 開ききった
        float depth, depthGoal; // 手前から何枚目か
        float startedAt;
        bool ended, closing;
        int exitCode;
        float cellWidth, cellHeight;
        int drawnVersion = -1;
        bool dirty = true, cursorBlinkOn = true;
        readonly byte[] buffer = new byte[16384];

        public Vector2 PixelSize { get; private set; }
        public bool Closing => closing;
        public bool Gone => closing && openness <= 0;
        public int ExitCode => exitCode;

        /// <summary>ラッパーからの接続通知。ローカルシェルのウィンドウだけが受け付ける。</summary>
        public event System.Action<TerminalWindow, OpenRequest> OpenRequested;

        /// <summary>このウィンドウを開かせた接続。ローカルシェルなら null。</summary>
        public OpenRequest Origin { get; private set; }
        public TerminalWindow Parent { get; private set; }

        public void OpenLocalShell(int cols, int rows, ShellIntegration integration)
        {
            title = "holoterm";
            Build(cols, rows);
            terminal.Osc += s =>
            {
                var request = OpenRequest.Parse(s, integration.Token);
                if (request != null) OpenRequested?.Invoke(this, request);
            };
            pty = PtySession.StartLoginShell(cols, rows, integration);
        }

        /// <summary>接続先のウィンドウ。OSC は購読しないので、接続先からは何も起動できない。</summary>
        public void OpenConnection(int cols, int rows, TerminalWindow parent, OpenRequest request)
        {
            Parent = parent;
            Origin = request;
            title = request.Title;
            if (title.Length > cols - 2) title = title.Substring(0, cols - 2);
            Build(cols, rows);
            pty = request.Start(cols, rows);
        }

        void Build(int cols, int rows)
        {
            startedAt = Time.time;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Hiragino Sans" }, FontSize);
            font.RequestCharactersInTexture("M", FontSize);
            font.GetCharacterInfo('M', out var m, FontSize);
            cellWidth = m.advance;
            cellHeight = Mathf.Round(FontSize * 1.25f);
            PixelSize = new Vector2(cols * cellWidth + Padding * 2, rows * cellHeight + Padding * 2 + TitleHeight);
            Font.textureRebuilt += OnFontRebuilt;

            flat = new Material(Resources.Load<Shader>("HolotermVertexColor"));
            back = new MeshLayer(transform, "Back", flat, 0);
            text = new MeshLayer(transform, "Text", font.material, 1);

            BuildHologram();

            terminal = new Terminal(cols, rows);
            terminal.Reply += Write;
            transform.localScale = Vector3.zero;
        }

        void Write(string s) => pty.Write(Encoding.UTF8.GetBytes(s));

        /// <summary>利用者からの入力。切断後の表示中は Enter で閉じる。</summary>
        public void Send(string s)
        {
            if (!ended) Write(s);
            else if (s == "\r") BeginClose();
        }

        public void BeginClose()
        {
            if (closing) return;
            closing = true;
            // 途中で閉じた場合は SIGHUP で切る
            if (!ended) { pty.Dispose(); exitCode = 129; ended = true; }
        }

        /// <summary>手前から何枚目か (0 が最前面)。</summary>
        public void SetDepth(int value) => depthGoal = value;

        void OnFontRebuilt(Font f)
        {
            if (f == font) dirty = true;
        }

        void Update()
        {
            Animate();
            if (!ended) ReadOutput();

            bool blink = !ended && depthGoal == 0 && Time.unscaledTime % 1f < 0.6f;
            if (dirty || blink != cursorBlinkOn || terminal.Version != drawnVersion)
            {
                cursorBlinkOn = blink;
                Redraw();
            }
        }

        void ReadOutput()
        {
            // 大量出力で描画が止まらないよう、1 フレームの読み込み量を制限する
            for (int i = 0; i < 64 && !closing; i++)
            {
                int n = pty.Read(buffer);
                if (n == 0) return;
                if (n < 0) { OnProcessEnd(); return; }
                terminal.Feed(buffer, n);
            }
        }

        void OnProcessEnd()
        {
            var code = pty.TryGetExitCode();
            if (code == null) return; // 次のフレームで回収する
            exitCode = code.Value;
            ended = true;
            pty.Dispose();

            // 接続に失敗した場合は、エラーを読めるように開いたままにする。
            // telnet は正常な切断でも 0 以外を返すので、すぐ終わった場合だけ
            bool failed = Origin != null && (Origin.Name == "ssh"
                ? exitCode == 255
                : exitCode != 0 && Time.time - startedAt < 5);
            if (!failed) { closing = true; return; }
            var message = Encoding.UTF8.GetBytes($"\r\n\x1b[0;1;33m[接続終了 ({exitCode}) - Enter で閉じる]\x1b[0m");
            terminal.Feed(message, message.Length);
        }

        void Animate()
        {
            openness = Mathf.MoveTowards(openness, closing ? 0 : 1, Time.deltaTime / (closing ? 0.35f : 0.7f));
            depth = Mathf.Lerp(depth, depthGoal, 1 - Mathf.Exp(-9 * Time.deltaTime));

            // 横線が伸びてから縦に開く。閉じるときは逆順
            float wide = Mathf.SmoothStep(0, 1, openness / 0.45f);
            float tall = Mathf.SmoothStep(0, 1, (openness - 0.45f) / 0.55f);
            transform.localScale = new Vector3(wide, Mathf.Lerp(0.006f, 1, tall), 1);

            // 漂う動き。文字が読みにくくならないよう小さく抑える。奥の窓は左上へ退く
            float time = Time.time + depth * 1.7f;
            transform.localPosition = new Vector3(-300 * depth, Mathf.Sin(time * 0.9f) * 7 + 215 * depth, 420 * depth);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.53f) * 1.1f, Mathf.Sin(time * 0.37f) * 2.2f, 0);

            // 奥の窓は暗くする
            float light = Mathf.Lerp(1, 0.4f, depth);
            var tint = new Color(light, light, light, 1);
            flat.color = glow.color = font.material.color = tint;
            int order = 100 - Mathf.RoundToInt(depthGoal) * 10;
            back.Renderer.sortingOrder = order;
            text.Renderer.sortingOrder = order + 1;
            hologram.Renderer.sortingOrder = order + 2;
        }

        void Redraw()
        {
            dirty = false;
            drawnVersion = terminal.Version;
            var screen = terminal.Screen;

            var request = new StringBuilder(title);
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
            foreach (var c in title)
            {
                Glyph(c, tx, top - TitleHeight + 10, Palette.Accent);
                tx += cellWidth * CharWidth.Of(c);
            }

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
            glow = new Material(Resources.Load<Shader>("HolotermGlow"));
            var layer = hologram = new MeshLayer(transform, "Hologram", glow, 2);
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
            if (closing || e.type != EventType.KeyDown) return;

            if (e.command)
            {
                if (e.keyCode == KeyCode.V) Paste(GUIUtility.systemCopyBuffer);
                else if (e.keyCode == KeyCode.W && Parent != null) BeginClose();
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
