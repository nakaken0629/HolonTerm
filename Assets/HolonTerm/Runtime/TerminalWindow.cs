using System.Text;
using HolonTerm.Core;
using UnityEngine;

namespace HolonTerm
{
    /// <summary>One terminal floating in space. Mesh units are pixels, with the origin at the center.</summary>
    public sealed class TerminalWindow : MonoBehaviour
    {
        const int FontSize = 28;
        const float Padding = 18;
        const float TitleHeight = 40;

        static float cellWidth, cellHeight;

        Terminal terminal;
        IPty pty;
        Font font;
        MeshLayer back, text, hologram;
        Material flat, glow;
        string title;
        float openness;        // 0: closed / 1: fully open
        float spacing, cameraLevel; // depth between levels, and the level the camera is at
        HoloSphere sphere;
        bool focused, waiting;
        float startedAt;
        bool ended, closing;
        int exitCode;
        int scrollOffset;      // how many lines back the view is scrolled
        float scrollRemainder;
        long historySeen;
        string preedit = "";
        Selection selection;
        string selectedText = "";  // what was selected. The selection is cleared if it is overwritten
        bool dragging;
        Camera view;
        Vector2 pointer;           // mouse position while dragging (GUI coordinates)
        float clickedAt = -1;
        Vector2Int clickedCell;
        int clicks;
        int drawnVersion = -1;
        bool dirty = true, cursorBlinkOn = true;
        readonly byte[] buffer = new byte[16384];

        public Vector2 PixelSize { get; private set; }
        public bool Closing => closing;
        public bool Gone => closing && openness <= 0 && SphereAmount <= 0 && CableAmount <= 0;

        // Values set by the movement effects (HolonTermApp)
        /// <summary>While false, the window does not appear inside its sphere.</summary>
        public bool Revealed { get; set; }
        public float SphereAmount { get; set; }
        public float CableAmount { get; set; }
        /// <summary>While 1, the cable is shown even with the camera inside a sphere.</summary>
        public float CableReveal { get; set; }
        /// <summary>How much to fade, to show what is behind.</summary>
        public float Ghosted { get; set; }

        /// <summary>
        /// View only while a connection opened from here is running. The shell is waiting for it to close,
        /// typed characters would be discarded, and Ctrl+C would break the waiting.
        /// </summary>
        public bool Waiting
        {
            get => waiting;
            set { if (waiting != value) { waiting = value; dirty = true; } }
        }

        static string WaitingLabel => "  [read only: " + Platform.SwitchName + "+↑ for the connection]";

        /// <summary>Skips the effects and makes it fully open.</summary>
        public void Settle()
        {
            Revealed = true;
            SphereAmount = CableAmount = 1;
            CableReveal = Ghosted = 0;
        }

        /// <summary>Removes the sphere and cable without effects, for closing.</summary>
        public void Remove() => SphereAmount = CableAmount = 0;
        public int ExitCode => exitCode;
        public float Openness => openness;
        /// <summary>The connection was lost and the window remains to show the error.</summary>
        public bool Disconnected => ended && !closing;
        /// <summary>Center and radius of the sphere around the window.</summary>
        public Vector3 Center => CenterAt(spacing, Radius);
        public Vector3 CenterAt(float spacing, float radius) =>
            new Vector3(Offset.x * radius, Offset.y * radius, Level * spacing);
        public float Radius { get; private set; }

        /// <summary>Connection notice from the wrapper. Only those from a shell that knows the secret arrive.</summary>
        public event System.Action<TerminalWindow, OpenRequest> OpenRequested;

        /// <summary>The connection that opened this window. Null for the local shell.</summary>
        public Connection Connection { get; private set; }
        /// <summary>Number of the request the calling wrapper is waiting on.</summary>
        public string RequestId { get; private set; }
        public TerminalWindow Parent { get; private set; }
        /// <summary>Opened without the origin waiting (ssh ... &amp;). No reply is sent on close.</summary>
        public bool Background { get; set; }
        /// <summary>Where moving back goes. Reassigned one step back when the origin closes.</summary>
        public TerminalWindow Ancestor { get; set; }
        public TerminalWindow LastChild { get; set; }
        /// <summary>Horizontal and vertical shift (times the sphere radius).</summary>
        public Vector2 Offset { get; set; }

        static void Measure()
        {
            if (cellWidth > 0) return;
            var probe = Font.CreateDynamicFontFromOSFont(Platform.Fonts, FontSize);
            probe.RequestCharactersInTexture("M", FontSize);
            probe.GetCharacterInfo('M', out var m, FontSize);
            cellWidth = m.advance;
            cellHeight = Mathf.Round(FontSize * 1.25f);
        }

        static Vector2 FrameSize(int cols, int rows) =>
            new Vector2(cols * cellWidth + Padding * 2, rows * cellHeight + Padding * 2 + TitleHeight);

        /// <summary>Columns and rows that fit in the given size (mesh units).</summary>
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
            pty.Resize(cols, rows); // the shell receives SIGWINCH
            PixelSize = FrameSize(cols, rows);
            historySeen = terminal.HistoryPushed;
            scrollOffset = 0;
            DrawHologram();
            dirty = true;
        }

        /// <summary>Positive goes back, negative forward. Sent as arrow keys to full-screen applications.</summary>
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

        /// <summary>Text being composed by the input method, drawn over the cursor position.</summary>
        public void SetPreedit(string value)
        {
            if (value == preedit) return;
            preedit = value;
            if (value.Length > 0) SetScroll(0);
            dirty = true;
        }

        /// <summary>Bottom left of the cursor (world coordinates), for placing the candidate list.</summary>
        public Vector3 CursorWorldPosition => transform.TransformPoint(new Vector3(
            -PixelSize.x / 2 + Padding + terminal.CursorX * cellWidth,
            PixelSize.y / 2 - TitleHeight - Padding - (terminal.CursorY + 1) * cellHeight));

        public void OpenLocalShell(int cols, int rows, ShellIntegration integration)
        {
            title = "HolonTerm";
            Build(cols, rows);
            Listen(integration.Token);
            pty = PtySession.StartLoginShell(cols, rows, integration);
        }

        public void OpenHostMenu(HostMenu menu)
        {
            title = "HolonTerm";
            Build(menu.Cols, menu.Rows);
            Listen(menu.Token);
            pty = menu;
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
            font = Font.CreateDynamicFontFromOSFont(Platform.Fonts, FontSize);
            Measure();
            PixelSize = FrameSize(cols, rows);
            Font.textureRebuilt += OnFontRebuilt;

            flat = new Material(Resources.Load<Shader>("HolonTermVertexColor"));
            back = new MeshLayer(transform, "Back", flat, 0);
            text = new MeshLayer(transform, "Text", font.material, 1);

            glow = new Material(Resources.Load<Shader>("HolonTermGlow"));
            hologram = new MeshLayer(transform, "Hologram", glow, 2);
            DrawHologram();

            sphere = new HoloSphere();

            terminal = new Terminal(cols, rows);
            terminal.Reply += Write;
            transform.localScale = Vector3.zero;
        }

        void Write(string s) => pty.Write(Encoding.UTF8.GetBytes(s));

        /// <summary>Input from the user. After disconnection, Enter closes the window.</summary>
        public void Send(string s)
        {
            if (!ended) Write(s);
            else if (s == "\r") BeginClose();
        }

        public void BeginClose()
        {
            if (closing) return;
            closing = true;
            // Closing while still running cuts it with SIGHUP
            if (!ended) { pty.Dispose(); exitCode = 129; ended = true; }
        }

        /// <summary>The depth it was opened at (0 is the first window). Larger is farther away.</summary>
        public int Level { get; set; }

        /// <summary>Depth between levels, and the level the camera is at now.</summary>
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
            // Limit reads per frame so that heavy output does not stall drawing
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
            if (code == null) return; // collect it in the next frame
            exitCode = code.Value;
            ended = true;
            pty.Dispose();

            // If the connection failed, stay open so the error can be read.
            // telnet returns non-zero even on a normal disconnect, so only when it ended quickly
            bool failed = Connection != null && (Connection.Last.Name == "ssh"
                ? exitCode == 255
                : exitCode != 0 && Time.time - startedAt < 5);
            if (!failed) { closing = true; return; }
            var message = Encoding.UTF8.GetBytes($"\r\n\x1b[0;1;33m[connection closed ({exitCode}) - press Enter to close]\x1b[0m");
            terminal.Feed(message, message.Length);
        }

        void Animate()
        {
            openness = Mathf.MoveTowards(openness, closing || !Revealed ? 0 : 1, Time.deltaTime / (closing ? (Level == 0 ? 0.35f : 0.5f) : Level == 0 ? 0.7f : 0.5f));

            // A horizontal line stretches, then opens vertically. The reverse when closing
            float wide = Mathf.SmoothStep(0, 1, openness / 0.45f);
            float tall = Mathf.SmoothStep(0, 1, (openness - 0.45f) / 0.55f);
            transform.localScale = new Vector3(wide, Mathf.Lerp(0.006f, 1, tall), 1);

            // Floating motion, kept small so the text stays readable
            float time = Time.time + Level * 1.7f;
            transform.localPosition = Center + new Vector3(0, Mathf.Sin(time * 0.9f) * 7);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.53f) * 1.1f, Mathf.Sin(time * 0.37f) * 2.2f, 0);

            // Fade a window being passed through, to show the one beyond
            float alpha = 1 - Mathf.SmoothStep(0, 1, (cameraLevel - Level - 0.01f) / 0.11f);
            flat.color = glow.color = font.material.color = new Color(1, 1, 1, alpha * (1 - Ghosted));
            // Nearer windows are drawn later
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
            // Shift left if it would pass the right edge; show the tail if longer than the screen width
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

        /// <summary>Decorations in front of and behind the body. The depth difference looks three-dimensional when tilted.</summary>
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
            // Dynamic fonts cannot handle characters outside the BMP
            char c = code <= 0xffff ? (char)code : '?';
            if (!font.GetCharacterInfo(c, out var g, FontSize)) return;
            text.Quad(
                new Vector3(x + g.minX, baseline + g.minY), new Vector3(x + g.minX, baseline + g.maxY),
                new Vector3(x + g.maxX, baseline + g.maxY), new Vector3(x + g.maxX, baseline + g.minY),
                g.uvBottomLeft, g.uvTopLeft, g.uvTopRight, g.uvBottomRight, color);
        }

        public bool Dragging => dragging;
        public string SelectedText => selection?.Text() ?? "";

        /// <summary>Select by dragging. Double click selects a word, triple click a line. Shift extends.</summary>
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
            // MouseUp may not arrive if the button is released outside the application
            if (!Input.GetMouseButton(0)) { EndDrag(); return; }

            // Dragging past the top or bottom scrolls while selecting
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

        /// <summary>Column and row under the mouse, from the intersection with the tilted plane. Out of range when off screen.</summary>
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

        /// <summary>Screen position (GUI coordinates) of a cell's center. For checking behavior.</summary>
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

        /// <param name="composing">The input method is composing. Keys that confirm or pick candidates are not sent to the shell.</param>
        public void HandleKey(Event e, bool composing)
        {
            if (closing) return;
            if (e.type == EventType.ScrollWheel) { Scroll(-e.delta.y); return; }
            if (e.type != EventType.KeyDown) return;

            if (Platform.Shortcut(e))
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
                // Take only the committed characters. The keyCode side belongs to the input method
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
                // Control characters and the macOS function key range were handled on the keyCode side
                if (c >= ' ' && c != 127 && (c < 0xf700 || c > 0xf8ff)) Type(c.ToString());
            }
        }

        // Typing returns to the current line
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

        // Do not overwrite the clipboard when nothing is selected
        void Copy()
        {
            var s = SelectedText;
            if (s.Length > 0) GUIUtility.systemCopyBuffer = s;
        }

        void Paste(string s)
        {
            if (waiting || string.IsNullOrEmpty(s)) return;
            s = s.Replace("\r\n", "\r").Replace('\n', '\r');
            // Remove ESC so pasted text cannot break out of bracketed paste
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
