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

        static float cellWidth, cellHeight;

        Terminal terminal;
        PtySession pty;
        Font font;
        MeshLayer back, text, hologram;
        Material flat, glow;
        string title;
        float openness;        // 0: 閉じている / 1: 開ききった
        float spacing, cameraLevel; // 奥行き方向の間隔と、カメラがいる段
        HoloSphere sphere;
        bool focused, waiting;
        float startedAt;
        bool ended, closing;
        int exitCode;
        int scrollOffset;      // 何行さかのぼって表示しているか
        float scrollRemainder;
        long historySeen;
        string preedit = "";
        Selection selection;
        string selectedText = "";  // 選択した内容。書き換わったら選択を解除する
        bool dragging;
        Camera view;
        Vector2 pointer;           // ドラッグ中のマウスの位置 (GUI 座標)
        float clickedAt = -1;
        Vector2Int clickedCell;
        int clicks;
        int drawnVersion = -1;
        bool dirty = true, cursorBlinkOn = true;
        readonly byte[] buffer = new byte[16384];

        public Vector2 PixelSize { get; private set; }
        public bool Closing => closing;
        public bool Gone => closing && openness <= 0 && SphereAmount <= 0 && CableAmount <= 0;

        // 移動の演出 (HolotermApp) が決める値
        /// <summary>false の間は球体の中にウィンドウを出さない。</summary>
        public bool Revealed { get; set; }
        public float SphereAmount { get; set; }
        public float CableAmount { get; set; }
        /// <summary>1 の間は、カメラが球体の中にいてもケーブルを見せる。</summary>
        public float CableReveal { get; set; }
        /// <summary>奥を見せるために薄くする割合。</summary>
        public float Ghosted { get; set; }

        /// <summary>
        /// 接続先のウィンドウが開いている間は閲覧だけにする。シェルは接続先が閉じるのを待っていて、
        /// 打った文字は捨てられ、Ctrl+C は待ち合わせを壊すため。
        /// </summary>
        public bool Waiting
        {
            get => waiting;
            set { if (waiting != value) { waiting = value; dirty = true; } }
        }

        const string WaitingLabel = "  [閲覧のみ: Cmd+Option+↑ で接続先へ]";

        /// <summary>演出を省いて、開ききった状態にする。</summary>
        public void Settle()
        {
            Revealed = true;
            SphereAmount = CableAmount = 1;
            CableReveal = Ghosted = 0;
        }

        /// <summary>閉じるときに、球体とケーブルを演出なしで消す。</summary>
        public void Remove() => SphereAmount = CableAmount = 0;
        public int ExitCode => exitCode;
        public float Openness => openness;
        /// <summary>接続が切れた後、エラーを表示して残っている。</summary>
        public bool Disconnected => ended && !closing;
        /// <summary>ウィンドウを包む球体の中心と半径。</summary>
        public Vector3 Center => CenterAt(spacing, Radius);
        public Vector3 CenterAt(float spacing, float radius) =>
            new Vector3(Offset.x * radius, Offset.y * radius, Level * spacing);
        public float Radius { get; private set; }

        /// <summary>ラッパーからの接続通知。合言葉を知るシェルからのものだけが届く。</summary>
        public event System.Action<TerminalWindow, OpenRequest> OpenRequested;

        /// <summary>このウィンドウを開かせた接続。ローカルシェルなら null。</summary>
        public Connection Connection { get; private set; }
        /// <summary>開かせた側のラッパーが待っている要求の番号。</summary>
        public string RequestId { get; private set; }
        public TerminalWindow Parent { get; private set; }
        /// <summary>接続元が待たずに開いた (ssh ... &amp;)。閉じても返事を送らない。</summary>
        public bool Background { get; set; }
        /// <summary>移動で手前に戻る先。接続元が閉じたら、その手前に付け替える。</summary>
        public TerminalWindow Ancestor { get; set; }
        public TerminalWindow LastChild { get; set; }
        /// <summary>左右と上下のずれ (球体の半径の何倍か)。</summary>
        public Vector2 Offset { get; set; }

        static void Measure()
        {
            if (cellWidth > 0) return;
            var probe = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Hiragino Sans" }, FontSize);
            probe.RequestCharactersInTexture("M", FontSize);
            probe.GetCharacterInfo('M', out var m, FontSize);
            cellWidth = m.advance;
            cellHeight = Mathf.Round(FontSize * 1.25f);
        }

        static Vector2 FrameSize(int cols, int rows) =>
            new Vector2(cols * cellWidth + Padding * 2, rows * cellHeight + Padding * 2 + TitleHeight);

        /// <summary>指定の大きさ (メッシュの単位) に収まる桁数と行数。</summary>
        public static Vector2Int GridFor(Vector2 area)
        {
            Measure();
            return new Vector2Int(
                Mathf.Clamp(Mathf.FloorToInt((area.x - Padding * 2) / cellWidth), 20, 400),
                Mathf.Clamp(Mathf.FloorToInt((area.y - Padding * 2 - TitleHeight) / cellHeight), 5, 150));
        }

        public void Resize(int cols, int rows)
        {
            if (cols == terminal.Cols && rows == terminal.Rows) return;
            ClearSelection();
            terminal.Resize(cols, rows);
            pty.Resize(cols, rows); // シェルには SIGWINCH が届く
            PixelSize = FrameSize(cols, rows);
            historySeen = terminal.HistoryPushed;
            scrollOffset = 0;
            DrawHologram();
            dirty = true;
        }

        /// <summary>正で過去へ、負で現在へ。全画面アプリでは矢印キーとして送る。</summary>
        public void Scroll(float lines)
        {
            scrollRemainder += lines;
            int n = (int)scrollRemainder;
            if (n == 0) return;
            scrollRemainder -= n;
            if (terminal.AlternateScreen)
            {
                for (int i = 0; i < Mathf.Abs(n); i++) Send(Special(n > 0 ? KeyCode.UpArrow : KeyCode.DownArrow, false));
                return;
            }
            SetScroll(scrollOffset + n);
        }

        void SetScroll(int value)
        {
            value = Mathf.Clamp(value, 0, terminal.HistoryCount);
            if (value == scrollOffset) return;
            scrollOffset = value;
            dirty = true;
        }

        /// <summary>日本語入力の変換中の文字列。カーソル位置に重ねて表示する。</summary>
        public void SetPreedit(string value)
        {
            if (value == preedit) return;
            preedit = value;
            if (value.Length > 0) SetScroll(0);
            dirty = true;
        }

        /// <summary>カーソルの左下の位置 (ワールド座標)。変換候補の表示位置に使う。</summary>
        public Vector3 CursorWorldPosition => transform.TransformPoint(new Vector3(
            -PixelSize.x / 2 + Padding + terminal.CursorX * cellWidth,
            PixelSize.y / 2 - TitleHeight - Padding - (terminal.CursorY + 1) * cellHeight));

        public void OpenLocalShell(int cols, int rows, ShellIntegration integration)
        {
            title = "holoterm";
            Build(cols, rows);
            Listen(integration.Token);
            pty = PtySession.StartLoginShell(cols, rows, integration);
        }

        public void OpenConnection(int cols, int rows, TerminalWindow parent, string requestId, Connection connection)
        {
            Parent = parent;
            RequestId = requestId;
            Connection = connection;
            title = connection.Title;
            Build(cols, rows);
            if (connection.Token != null) Listen(connection.Token);
            pty = connection.Start(cols, rows);
        }

        void Listen(string token)
        {
            var reader = new OpenRequestReader(token);
            terminal.Osc += s =>
            {
                var request = reader.Read(s);
                if (request != null) OpenRequested?.Invoke(this, request);
            };
        }

        void Build(int cols, int rows)
        {
            startedAt = Time.time;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Hiragino Sans" }, FontSize);
            Measure();
            PixelSize = FrameSize(cols, rows);
            Font.textureRebuilt += OnFontRebuilt;

            flat = new Material(Resources.Load<Shader>("HolotermVertexColor"));
            back = new MeshLayer(transform, "Back", flat, 0);
            text = new MeshLayer(transform, "Text", font.material, 1);

            glow = new Material(Resources.Load<Shader>("HolotermGlow"));
            hologram = new MeshLayer(transform, "Hologram", glow, 2);
            DrawHologram();

            sphere = new HoloSphere();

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

        /// <summary>何段目に開いたか (0 が最初のウィンドウ)。段が大きいほど奥に置く。</summary>
        public int Level { get; set; }

        /// <summary>段の間隔と、カメラがいまいる段。</summary>
        public void Place(float spacing, float radius, float cameraLevel, bool focused)
        {
            Radius = radius;
            this.spacing = spacing;
            this.cameraLevel = cameraLevel;
            this.focused = focused;
        }

        void OnFontRebuilt(Font f)
        {
            if (f == font) dirty = true;
        }

        void Update()
        {
            Animate();
            if (!ended) ReadOutput();

            long pushed = terminal.HistoryPushed;
            if (scrollOffset > 0) SetScroll(scrollOffset + (int)(pushed - historySeen));
            historySeen = pushed;
            if (terminal.AlternateScreen) SetScroll(0);
            scrollOffset = Mathf.Min(scrollOffset, terminal.HistoryCount);

            if (dragging) UpdateDrag();
            else if (selection != null && terminal.Version != drawnVersion && selection.Text() != selectedText)
                ClearSelection();

            bool blink = !ended && focused && Time.unscaledTime % 1f < 0.6f;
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
            bool failed = Connection != null && (Connection.Last.Name == "ssh"
                ? exitCode == 255
                : exitCode != 0 && Time.time - startedAt < 5);
            if (!failed) { closing = true; return; }
            var message = Encoding.UTF8.GetBytes($"\r\n\x1b[0;1;33m[接続終了 ({exitCode}) - Enter で閉じる]\x1b[0m");
            terminal.Feed(message, message.Length);
        }

        void Animate()
        {
            openness = Mathf.MoveTowards(openness, closing || !Revealed ? 0 : 1, Time.deltaTime / (closing ? (Level == 0 ? 0.35f : 0.5f) : Level == 0 ? 0.7f : 0.5f));

            // 横線が伸びてから縦に開く。閉じるときは逆順
            float wide = Mathf.SmoothStep(0, 1, openness / 0.45f);
            float tall = Mathf.SmoothStep(0, 1, (openness - 0.45f) / 0.55f);
            transform.localScale = new Vector3(wide, Mathf.Lerp(0.006f, 1, tall), 1);

            // 漂う動き。文字が読みにくくならないよう小さく抑える
            float time = Time.time + Level * 1.7f;
            transform.localPosition = Center + new Vector3(0, Mathf.Sin(time * 0.9f) * 7);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.53f) * 1.1f, Mathf.Sin(time * 0.37f) * 2.2f, 0);

            // 通り抜けるウィンドウは薄くして、先にあるウィンドウを見せる
            float alpha = 1 - Mathf.SmoothStep(0, 1, (cameraLevel - Level - 0.01f) / 0.11f);
            flat.color = glow.color = font.material.color = new Color(1, 1, 1, alpha * (1 - Ghosted));
            // 手前のウィンドウほど後に描く
            int order = 1000 - Level * 10;
            back.Renderer.sortingOrder = order;
            text.Renderer.sortingOrder = order + 1;
            hologram.Renderer.sortingOrder = order + 2;
            sphere.Set(Center, Radius * SphereAmount, order, Disconnected);
        }

        void Redraw()
        {
            dirty = false;
            drawnVersion = terminal.Version;
            var request = new StringBuilder(title).Append(WaitingLabel).Append(preedit).Append("▲0123456789");
            for (int y = 0; y < terminal.Rows; y++)
                for (int x = 0; x < terminal.Cols; x++)
                {
                    int ch = terminal.ViewCell(x, y, scrollOffset).Ch;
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
                    var cell = terminal.ViewCell(x, y, scrollOffset);
                    var style = cell.Style;
                    bool cursor = scrollOffset == 0 && preedit.Length == 0 && terminal.CursorVisible && cursorBlinkOn && x == terminal.CursorX && y == terminal.CursorY;
                    var fg = Palette.Resolve(style.Fg, Palette.Foreground);
                    var bg = Palette.Resolve(style.Bg, Palette.Background);
                    bool inverse = (style.Flags & CellFlags.Inverse) != 0;
                    if (inverse) { var t = fg; fg = bg; bg = t; fg.a = 255; bg.a = 255; }
                    bool selected = selection != null && selection.Contains(terminal.LineId(y, scrollOffset), x);
                    if (selected) { fg = Palette.Foreground; bg = Palette.Selection; }
                    if (cursor) { fg = new Color32(0, 10, 20, 255); bg = Palette.Accent; }

                    float x0 = originX + x * cellWidth, y1 = originY - y * cellHeight, y0 = y1 - cellHeight;
                    if (cursor || selected || inverse || style.Bg != Style.Default) back.Rect(x0, y0, x0 + cellWidth, y1, bg);
                    if ((style.Flags & CellFlags.Underline) != 0) back.Rect(x0, y0 + 2, x0 + cellWidth, y0 + 4, fg);
                    if (cell.Ch > ' ' && !UnderPreedit(x, y)) Glyph(cell.Ch, x0, y1 - FontSize * 0.98f, fg);
                }

            DrawTitle(left, top);
            if (scrollOffset > 0) DrawScrollBar(originY);
            if (preedit.Length > 0) DrawPreedit(originX, originY);

            back.Apply();
            text.Apply();
        }

        bool UnderPreedit(int x, int y)
        {
            if (preedit.Length == 0 || y != terminal.CursorY) return false;
            int width = 0;
            foreach (var c in preedit) width += CharWidth.Of(c);
            int from = Mathf.Max(0, Mathf.Min(terminal.CursorX, terminal.Cols - width));
            return x >= from && x < from + width;
        }

        void DrawTitle(float left, float top)
        {
            float x = left + Padding, baseline = top - TitleHeight + 10;
            string mark = scrollOffset > 0 ? "▲" + scrollOffset : "";
            float limit = -left - Padding - (mark.Length + 1) * cellWidth;
            foreach (var c in waiting ? title + WaitingLabel : title)
            {
                float width = cellWidth * CharWidth.Of(c);
                if (x + width > limit) break;
                Glyph(c, x, baseline, Palette.Accent);
                x += width;
            }
            x = -left - Padding - mark.Length * cellWidth;
            foreach (var c in mark) { Glyph(c, x, baseline, Palette.Accent); x += cellWidth; }
        }

        void DrawScrollBar(float originY)
        {
            float height = terminal.Rows * cellHeight;
            float total = terminal.HistoryCount + terminal.Rows;
            float thumb = Mathf.Max(20, height * terminal.Rows / total);
            float y0 = originY - height + (height - thumb) * scrollOffset / terminal.HistoryCount;
            float x1 = PixelSize.x / 2 - 6;
            back.Rect(x1 - 5, y0, x1, y0 + thumb, Palette.Accent);
        }

        void DrawPreedit(float originX, float originY)
        {
            // 右端を超える場合は左へ寄せ、画面幅より長ければ末尾を表示する
            int start = 0, total = 0;
            foreach (var c in preedit) total += CharWidth.Of(c);
            while (total > terminal.Cols) total -= CharWidth.Of(preedit[start++]);

            float x = originX + Mathf.Min(terminal.CursorX, terminal.Cols - total) * cellWidth;
            float y1 = originY - terminal.CursorY * cellHeight, y0 = y1 - cellHeight;
            var background = new Color32(30, 60, 100, 255);
            for (int i = start; i < preedit.Length; i++)
            {
                float width = cellWidth * CharWidth.Of(preedit[i]);
                back.Rect(x, y0, x + width, y1, background);
                back.Rect(x, y0 + 2, x + width, y0 + 4, Palette.Accent);
                Glyph(preedit[i], x, y1 - FontSize * 0.98f, Palette.Foreground);
                x += width;
            }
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
        void DrawHologram()
        {
            var layer = hologram;
            layer.Clear();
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

        public bool Dragging => dragging;
        public string SelectedText => selection?.Text() ?? "";

        /// <summary>ドラッグで選択。2 回押しで単語、3 回押しで行。Shift で範囲を伸ばす。</summary>
        public void HandleMouse(Event e, Camera camera)
        {
            if (closing || openness <= 0 || e.button != 0) return;
            view = camera;
            pointer = e.mousePosition;
            if (e.type == EventType.MouseDown) BeginDrag(e.shift);
            else if (dragging && e.type == EventType.MouseDrag) UpdateSelection();
            else if (dragging && e.type == EventType.MouseUp) EndDrag();
        }

        void BeginDrag(bool extend)
        {
            if (!PickCell(out var cell, out var local) || cell.y < 0 ||
                Mathf.Abs(local.x) > PixelSize.x / 2 || local.y < -PixelSize.y / 2)
            {
                ClearSelection();
                return;
            }
            var at = PositionOf(cell);

            bool again = Time.unscaledTime - clickedAt < 0.4f && cell == clickedCell;
            clicks = again ? clicks % 3 + 1 : 1;
            clickedAt = Time.unscaledTime;
            clickedCell = cell;

            if (extend && selection != null) selection.Extend(at);
            else selection = new Selection(terminal, at, (SelectionUnit)(clicks - 1));
            dragging = true;
            dirty = true;
        }

        void EndDrag()
        {
            UpdateSelection();
            dragging = false;
            if (selection.Active) selectedText = selection.Text();
            else ClearSelection();
        }

        void UpdateDrag()
        {
            // アプリの外でボタンを離すと MouseUp が届かないことがある
            if (!Input.GetMouseButton(0)) { EndDrag(); return; }

            // 上下にはみ出したら、選びながらスクロールする
            if (!terminal.AlternateScreen && PickCell(out var cell, out _))
            {
                if (cell.y < 0) Scroll(20 * Time.deltaTime);
                else if (cell.y >= terminal.Rows) Scroll(-20 * Time.deltaTime);
            }
            UpdateSelection();
        }

        void UpdateSelection()
        {
            if (PickCell(out var cell, out _) && selection.Extend(PositionOf(cell))) dirty = true;
        }

        TextPosition PositionOf(Vector2Int cell) => new TextPosition(
            terminal.LineId(Mathf.Clamp(cell.y, 0, terminal.Rows - 1), scrollOffset),
            Mathf.Clamp(cell.x, 0, terminal.Cols - 1));

        /// <summary>マウスの指す桁と行。傾いた面との交点から求める。画面外なら範囲外の値になる。</summary>
        bool PickCell(out Vector2Int cell, out Vector2 local)
        {
            cell = default;
            local = default;
            var ray = view.ScreenPointToRay(new Vector3(pointer.x, UnityEngine.Screen.height - pointer.y));
            if (!new Plane(transform.forward, transform.position).Raycast(ray, out float distance)) return false;
            local = transform.InverseTransformPoint(ray.GetPoint(distance));
            cell = new Vector2Int(
                Mathf.FloorToInt((local.x + PixelSize.x / 2 - Padding) / cellWidth),
                Mathf.FloorToInt((PixelSize.y / 2 - TitleHeight - Padding - local.y) / cellHeight));
            return true;
        }

        /// <summary>セルの中心の画面上の位置 (GUI 座標)。動作確認用。</summary>
        public Vector2 CellScreenPosition(int col, int row, Camera camera)
        {
            var p = camera.WorldToScreenPoint(transform.TransformPoint(new Vector3(
                -PixelSize.x / 2 + Padding + (col + 0.5f) * cellWidth,
                PixelSize.y / 2 - TitleHeight - Padding - (row + 0.5f) * cellHeight)));
            return new Vector2(p.x, UnityEngine.Screen.height - p.y);
        }

        void ClearSelection()
        {
            dragging = false;
            if (selection == null) return;
            selection = null;
            dirty = true;
        }

        /// <param name="composing">日本語入力の変換中。確定や候補選択のキーをシェルに送らない。</param>
        public void HandleKey(Event e, bool composing)
        {
            if (closing) return;
            if (e.type == EventType.ScrollWheel) { Scroll(-e.delta.y); return; }
            if (e.type != EventType.KeyDown) return;

            if (e.command)
            {
                if (e.keyCode == KeyCode.V) Paste(GUIUtility.systemCopyBuffer);
                else if (e.keyCode == KeyCode.C) Copy();
                else if (e.keyCode == KeyCode.W && Connection != null && !waiting) BeginClose();
                else if (e.keyCode == KeyCode.UpArrow) Scroll(terminal.Rows - 1);
                else if (e.keyCode == KeyCode.DownArrow) Scroll(1 - terminal.Rows);
                return;
            }

            if (e.shift && (e.keyCode == KeyCode.PageUp || e.keyCode == KeyCode.PageDown))
            {
                Scroll((e.keyCode == KeyCode.PageUp ? 1 : -1) * (terminal.Rows - 1));
                return;
            }

            if (waiting) return;

            var seq = composing ? null : Special(e.keyCode, e.shift);
            if (seq != null) Type(seq);
            else if (composing)
            {
                // 確定した文字だけを受け取る。keyCode 側の操作は入力メソッドのもの
                char c = e.character;
                if (c > ' ' && c != 127 && (c < 0xf700 || c > 0xf8ff)) Type(c.ToString());
            }
            else if (e.control)
            {
                if (e.keyCode >= KeyCode.A && e.keyCode <= KeyCode.Z) Type(((char)(e.keyCode - KeyCode.A + 1)).ToString());
                else if (e.keyCode == KeyCode.Space) Type("\0");
                else if (e.keyCode == KeyCode.LeftBracket) Type("\x1b");
                else if (e.keyCode == KeyCode.Backslash) Type("\x1c");
                else if (e.keyCode == KeyCode.RightBracket) Type("\x1d");
            }
            else
            {
                char c = e.character;
                // 制御文字と macOS のファンクションキー領域は keyCode 側で処理済み
                if (c >= ' ' && c != 127 && (c < 0xf700 || c > 0xf8ff)) Type(c.ToString());
            }
        }

        // キー入力したら現在の行に戻る
        void Type(string s)
        {
            ClearSelection();
            SetScroll(0);
            Send(s);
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

        // 何も選んでいないときは、クリップボードを書き換えない
        void Copy()
        {
            var s = SelectedText;
            if (s.Length > 0) GUIUtility.systemCopyBuffer = s;
        }

        void Paste(string s)
        {
            if (waiting || string.IsNullOrEmpty(s)) return;
            s = s.Replace("\r\n", "\r").Replace('\n', '\r');
            // 貼り付け内容で bracketed paste を抜けられないよう ESC を除く
            if (terminal.BracketedPaste) s = "\x1b[200~" + s.Replace("\x1b", "") + "\x1b[201~";
            Type(s);
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            pty?.Dispose();
            sphere?.Destroy();
        }
    }
}
