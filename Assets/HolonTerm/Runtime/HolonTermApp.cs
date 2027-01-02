using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HolonTerm.Core;
using UnityEngine;

namespace HolonTerm
{
    public sealed partial class HolonTermApp : MonoBehaviour
    {
        const float Margin = 1.25f; // room around the window that shows the background
        const float ResizeDelay = 0.15f;
        const float Spacing = 4;      // depth between windows (times the base distance)
        const float Inside = 0.92f;   // camera distance from the window (times the sphere radius). Below 1 is inside the sphere
        const float BaseFov = 40;     // field of view that the spacing and lift are based on
        const float Lift = 0.25f;      // how high the camera rises while moving, to look down on the cable
        const float RootGap = 3;       // sideways distance between root windows (times the sphere radius)

        /// <summary>In the order they were opened.</summary>
        readonly List<TerminalWindow> windows = new List<TerminalWindow>();
        Vector2Int grid;
        float zoom = 1;           // text scale, changed with Cmd +/-
        string settingsPath;      // null when settings are neither read nor saved
        Vector2Int screenSize;
        float resizeAt = -1;
        string composition = "";
        bool composing;           // input method composition in this frame or the previous one
        string debugComposition;
        readonly HashSet<TerminalWindow> replied = new HashSet<TerminalWindow>();
        TerminalWindow current; // the window being viewed
        Camera cam;
        Cyberspace space;
        float distance = 1, radius = 1, spacing = 1; // values of the last frame
        Vector2 look, mouse; // -1..1 with the screen center at 0

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("HolonTerm").AddComponent<HolonTermApp>();

        void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 4; // keeps thin tilted lines from breaking up

            cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.008f, 0.012f, 0.035f);
            cam.fieldOfView = BaseFov;
            cam.farClipPlane = 20000;
            cam.allowHDR = false;
            cam.gameObject.AddComponent<PostFx>();
            space = new GameObject("Cyberspace").AddComponent<Cyberspace>();

            LoadSettings(); // before the grid, which depends on the text size
            screenSize = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            grid = CurrentGrid();
            Input.imeCompositionMode = IMECompositionMode.On;
            var root = OpenRoot(Vector2.zero);
            root.Settle();
            current = root;

            if (Debug.isDebugBuild) StartCoroutine(DebugCapture());
        }

        void LoadSettings()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-holontermSettings");
            if (i >= 0 && i + 1 < args.Length) settingsPath = args[i + 1];
            // Automatic captures neither depend on the user's settings nor change them
            else if (!Application.isEditor && Array.IndexOf(args, "-holontermShot") < 0)
                settingsPath = Settings.PathFor(Platform.Windows,
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    Platform.Mac ? null : Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"));
            if (settingsPath == null) return;

            var settings = Settings.Load(settingsPath);
            zoom = settings.FontScale;
            // Unity also remembers the mode of the last run. The settings file wins
            if (settings.FullScreen != UnityEngine.Screen.fullScreen) SetFullScreen(settings.FullScreen);
        }

        static void SetFullScreen(bool full)
        {
            if (full)
                UnityEngine.Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight,
                    FullScreenMode.FullScreenWindow);
            else
                // Smaller than a small monitor, so that the window is not taken for full screen
                UnityEngine.Screen.SetResolution(Mathf.Min(1440, Display.main.systemWidth * 9 / 10),
                    Mathf.Min(900, Display.main.systemHeight * 9 / 10), FullScreenMode.Windowed);
        }

        // F11 on Linux, where Unity has no key of its own for it. macOS and Windows have theirs
        bool HandleFullScreen(Event e)
        {
            if (Platform.Mac || Platform.Windows || e.type != EventType.KeyDown || e.keyCode != KeyCode.F11 ||
                e.shift || e.control || e.alt || e.command) return false;
            StartCoroutine(ToggleFullScreen());
            return true;
        }

        static IEnumerator ToggleFullScreen()
        {
            bool full = !IsFullScreen();
            // The window manager changed the mode without telling Unity, which then changes nothing.
            // Setting the mode the window is already in brings Unity up to date first
            if (UnityEngine.Screen.fullScreen == full)
            {
                SetFullScreen(!full);
                yield return new WaitForSeconds(0.5f);
            }
            SetFullScreen(full);
        }

        void OnApplicationQuit()
        {
            if (settingsPath == null) return;
            try
            {
                new Settings { FontScale = zoom, FullScreen = IsFullScreen() }.Save(settingsPath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e);
            }
        }

        // A Linux window manager can make the window full screen, or end it, without telling Unity. The size tells
        static bool IsFullScreen()
        {
            if (Platform.Mac || Platform.Windows) return UnityEngine.Screen.fullScreen;
            var monitor = UnityEngine.Screen.currentResolution;
            return UnityEngine.Screen.width == monitor.width && UnityEngine.Screen.height == monitor.height;
        }

        /// <summary>A window that does not come from a connection: a local shell, or the server menu.</summary>
        TerminalWindow OpenRoot(Vector2 offset)
        {
            var root = NewWindow();
            root.Root = root;
            root.Offset = offset;
            // Windows has no local shell to start from, so its root windows are lists of servers
            if (Platform.Windows || Array.IndexOf(Environment.GetCommandLineArgs(), "-holontermHostMenu") >= 0)
                root.OpenHostMenu(NewHostMenu());
            else
                root.OpenLocalShell(grid.x, grid.y, new ShellIntegration(Path.Combine(Application.persistentDataPath, "shell")));
            root.OpenRequested += OnOpenRequested;
            windows.Add(root);
            return root;
        }

        // Cmd+N (Ctrl+Shift+N on Windows and Linux): another root window, to the right of the others
        bool HandleNewWindow(Event e)
        {
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.N || !Platform.Shortcut(e)) return false;
            float right = float.MinValue;
            foreach (var w in windows)
                if (w.Root == w && !w.Closing) right = Mathf.Max(right, w.Offset.x);
            try
            {
                var root = OpenRoot(new Vector2(right == float.MinValue ? 0 : right + RootGap, 0));
                current = root;
                Fly(root, Appear(root));
            }
            catch (InvalidOperationException ex)
            {
                Debug.LogException(ex);
            }
            return true;
        }

        /// <summary>Where to go when a window closes: back where it came from, else the nearest root.</summary>
        TerminalWindow NextAfter(TerminalWindow closed)
        {
            var next = OpenAncestor(closed);
            if (next != null) return next;
            foreach (var w in windows)
                if (!w.Closing && (next == null || (w.Offset - closed.Offset).sqrMagnitude < (next.Offset - closed.Offset).sqrMagnitude))
                    next = w;
            return next;
        }

        HostMenu NewHostMenu()
        {
            var ssh = Platform.Windows
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "ssh.exe")
                : "/usr/bin/ssh";
            var config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "config");
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-holontermSshConfig");
            if (i >= 0 && i + 1 < args.Length) config = args[i + 1];
            return new HostMenu(ssh, config, Path.Combine(Application.persistentDataPath, "recent-hosts.txt"), grid.x, grid.y);
        }

        static TerminalWindow NewWindow() => new GameObject("TerminalWindow").AddComponent<TerminalWindow>();

        TerminalWindow Focused => current != null && !current.Closing ? current : windows.FindLast(w => !w.Closing);

        static TerminalWindow OpenAncestor(TerminalWindow w)
        {
            var a = w.Ancestor;
            while (a != null && a.Closing) a = a.Ancestor;
            return a;
        }

        // A position that does not overlap a sphere at the same depth. If straight ahead is taken, shift randomly left or right
        Vector2 FreeOffset(TerminalWindow parent, int level)
        {
            var offset = parent.Offset;
            for (int i = 0; i < 100 && windows.Exists(w => w.Level == level && (w.Offset - offset).magnitude < 2.3f); i++)
            {
                float side = UnityEngine.Random.value < 0.5f ? -1 : 1;
                float angle = UnityEngine.Random.Range(-25f, 25f) * Mathf.Deg2Rad;
                float length = UnityEngine.Random.Range(2.4f, 3.2f) + i * 0.1f; // go farther when crowded
                offset = parent.Offset + new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            }
            return offset;
        }

        void OnOpenRequested(TerminalWindow parent, OpenRequest request)
        {
            if (!request.OpensShell())
            {
                // A background caller is not waiting for a reply. Sending one would type it into its prompt
                if (!request.Background) parent.Send(OpenRequest.Response(request.Id, "pass"));
                return;
            }
            var child = NewWindow();
            child.Level = parent.Level + 1;
            child.Root = parent.Root;
            child.Offset = FreeOffset(parent, child.Level);
            child.Background = request.Background;
            child.Ancestor = parent;
            try
            {
                var connection = parent.Connection == null ? Connection.FromLocal(request) : parent.Connection.Next(request);
                child.OpenConnection(grid.x, grid.y, parent, request.Id, connection);
                child.OpenRequested += OnOpenRequested;
                windows.Add(child);
                Cable.Connect(parent, child);
                current = child; // go and view the new connection
                parent.LastChild = child;
                Fly(child, Open(parent, child));
            }
            catch (InvalidOperationException e)
            {
                Debug.LogException(e);
                Destroy(child.gameObject);
                if (!request.Background) parent.Send(OpenRequest.Response(request.Id, "pass"));
            }
        }

        // Mesh units per screen pixel. Text is a little smaller on non-Retina screens
        float UnitsPerPixel => 1 / (zoom * (UnityEngine.Screen.dpi > 150 ? 0.8f : 0.5f));

        Vector2 ViewSize => new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height) * UnitsPerPixel;

        Vector2Int CurrentGrid() => TerminalWindow.GridFor(ViewSize / Margin);

        void FollowScreenSize()
        {
            var size = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            if (size != screenSize)
            {
                screenSize = size;
                resizeAt = Time.unscaledTime + ResizeDelay; // do not resize repeatedly while dragging
            }
            if (resizeAt < 0 || Time.unscaledTime < resizeAt) return;
            resizeAt = -1;
            grid = CurrentGrid();
            foreach (var w in windows) w.Resize(grid.x, grid.y);
        }

        void SetZoom(float value)
        {
            zoom = Mathf.Clamp(value, Settings.MinFontScale, Settings.MaxFontScale);
            resizeAt = Time.unscaledTime;
        }

        bool HandleZoom(Event e)
        {
            if (e.type != EventType.KeyDown || !Platform.ZoomShortcut(e)) return false;
            switch (e.keyCode)
            {
                // On JIS keyboards + is on the ; key
                case KeyCode.Equals: case KeyCode.Plus: case KeyCode.Semicolon: case KeyCode.KeypadPlus: SetZoom(zoom * 1.1f); return true;
                case KeyCode.Minus: case KeyCode.KeypadMinus: SetZoom(zoom / 1.1f); return true;
                case KeyCode.Alpha0: case KeyCode.Keypad0: SetZoom(1); return true;
                default: return false;
            }
        }

        void UpdateComposition()
        {
            var next = debugComposition ?? Input.compositionString;
            composing = next.Length > 0 || composition.Length > 0;
            composition = next;

            var focused = Focused;
            foreach (var w in windows) w.SetPreedit(w == focused && !w.Waiting ? composition : "");
            if (focused == null) return;
            var p = cam.WorldToScreenPoint(focused.CursorWorldPosition);
            Input.compositionCursorPos = new Vector2(p.x, UnityEngine.Screen.height - p.y);
        }

        void Update()
        {
            FollowScreenSize();
            UpdateComposition();

            foreach (var w in windows.ToArray())
            {
                // As soon as a window starts closing, reply to the wrapper and give focus back to the parent
                if (w.Closing && replied.Add(w))
                {
                    // A root takes the connections opened from it along
                    if (w.Root == w)
                        windows.ForEach(o => { if (o != w && o.Root == w) { o.BeginClose(); o.Remove(); } });
                    else if (!w.Background && w.Parent != null && !w.Parent.Closing)
                        w.Parent.Send(OpenRequest.Response(w.RequestId, w.ExitCode.ToString()));

                    // If the viewed window closes, go back to where it came from. Others just disappear
                    var next = NextAfter(w);
                    if (w == current && next != null)
                    {
                        current = next;
                        Fly(w, Return(w, next));
                    }
                    else w.Remove();
                }
                if (w.Gone)
                {
                    windows.Remove(w);
                    foreach (var child in windows)
                        if (child.Ancestor == w) child.Ancestor = w.Ancestor;
                    replied.Remove(w);
                    Destroy(w.gameObject);
                }
            }
            if (windows.Count == 0) Application.Quit();
            foreach (var w in windows) w.Waiting = windows.Exists(o => o.Parent == w && !o.Background && !o.Closing);

            // Fit the whole window with a margin. Columns and rows follow the screen, so one unit normally stays one size on screen
            var frame = Focused != null ? Focused.PixelSize : windows.Count > 0 ? windows[0].PixelSize : ViewSize;
            float height = Mathf.Max(ViewSize.y, Mathf.Max(frame.y, frame.x / cam.aspect) * 1.1f);

            // The sphere just fits the window including its frame decorations (30 outward, 70 in depth).
            // The camera sits inside it, and the field of view is widened to keep the window's apparent size
            radius = new Vector3(frame.x / 2 + 30, frame.y / 2 + 30, 70).magnitude + 10;
            distance = radius * Inside;
            cam.fieldOfView = 2 * Mathf.Atan(height * 0.5f / distance) * Mathf.Rad2Deg;

            // Swing the viewpoint a little with the mouse position
            // Hold the viewpoint while selecting text so the target does not move
            if (Focused == null || !Focused.Dragging) look = Vector2.Lerp(look, mouse, 1 - Mathf.Exp(-4 * Time.deltaTime));
            // The wide field of view exaggerates perspective, so swing less the closer the camera is
            float baseDistance = height * 0.5f / Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad);
            float sway = Mathf.Min(1, distance / baseDistance);
            var rotation = Quaternion.Euler(-look.y * 3 * sway, look.x * 5 * sway, 0);

            var focused = Focused;
            spacing = Mathf.Max(baseDistance * Spacing, radius * 3);
            cam.farClipPlane = Mathf.Max(20000, spacing * 2);
            if (flight == null && focused != null) viewPoint = focused.CenterAt(spacing, radius);
            float viewLevel = viewPoint.z / spacing; // between levels while moving
            foreach (var w in windows) w.Place(spacing, radius, viewLevel, w == focused);
            space.Travel(viewPoint.z);
            float between = Mathf.Sin(Mathf.Repeat(viewLevel, 1) * Mathf.PI);
            float lift = Mathf.Max(rise, between) * baseDistance * Lift;
            cam.transform.SetPositionAndRotation(viewPoint + rotation * new Vector3(0, 0, -distance) + new Vector3(0, lift, 0), rotation);

            Cable.CameraOutside = float.MaxValue;
            foreach (var w in windows)
                Cable.CameraOutside = Mathf.Min(Cable.CameraOutside, Vector3.Distance(cam.transform.position, w.Center) - w.Radius);
        }

        void OnGUI()
        {
            if (windows.Count == 0) return;
            var e = Event.current;
            if (e.isMouse || e.type == EventType.Repaint)
            {
                var p = e.mousePosition;
                bool inside = p.x >= 0 && p.y >= 0 && p.x <= UnityEngine.Screen.width && p.y <= UnityEngine.Screen.height;
                mouse = inside ? new Vector2(p.x / UnityEngine.Screen.width * 2 - 1, 1 - p.y / UnityEngine.Screen.height * 2) : Vector2.zero;
            }
            HandleInput(e);
        }

        void HandleInput(Event e)
        {
            if (e.isMouse) Focused?.HandleMouse(e, cam);
            else if (!HandleFullScreen(e) && !HandleZoom(e) && !HandleNewWindow(e) && !HandleSwitch(e)) Focused?.HandleKey(e, composing);
        }

        // Cmd (Ctrl+Shift on Windows and Linux) and arrows move without closing: up to the connection, down to the origin,
        // left/right to a sibling, which for a root is another root
        bool HandleSwitch(Event e)
        {
            if (e.type != EventType.KeyDown || !Platform.Shortcut(e)) return false;
            var from = Focused;
            if (from == null) return false;
            TerminalWindow to = null;
            switch (e.keyCode)
            {
                case KeyCode.UpArrow:
                    // Choose the waiting connection, then the last viewed one, then the newest
                    var children = windows.FindAll(w => !w.Closing && OpenAncestor(w) == from);
                    to = children.Find(w => w.Parent == from && !w.Background)
                         ?? (children.Contains(from.LastChild) ? from.LastChild : null)
                         ?? (children.Count > 0 ? children[children.Count - 1] : null);
                    break;
                case KeyCode.DownArrow:
                    to = OpenAncestor(from);
                    break;
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                    var parent = OpenAncestor(from);
                    var siblings = windows.FindAll(w => !w.Closing && OpenAncestor(w) == parent);
                    siblings.Sort((a, b) => a.Offset.x.CompareTo(b.Offset.x));
                    int i = siblings.IndexOf(from) + (e.keyCode == KeyCode.RightArrow ? 1 : -1);
                    if (i >= 0 && i < siblings.Count) to = siblings[i];
                    break;
                default:
                    return false;
            }
            if (to == null) return true;
            current = to;
            var back = OpenAncestor(to);
            if (back != null) back.LastChild = to;
            Fly(null, Visit(to));
            return true;
        }

        // Goes through the same entry point as real mouse input, without touching the clipboard
        void DebugSelect(bool drag, int[] v)
        {
            var w = Focused;
            if (w == null) return;
            void Mouse(EventType type, int col, int row) => w.HandleMouse(
                new Event { type = type, button = 0, mousePosition = w.CellScreenPosition(col, row, cam) }, cam);
            for (int i = 0; i < (drag ? 1 : v[2]); i++)
            {
                Mouse(EventType.MouseDown, v[0], v[1]);
                if (drag) Mouse(EventType.MouseDrag, v[2], v[3]);
                Mouse(EventType.MouseUp, drag ? v[2] : v[0], drag ? v[3] : v[1]);
            }
            Debug.Log("[selected]" + w.SelectedText + "[/selected]");
        }

        // For checking development builds: -holontermType <input> -holontermShot <png>
        // -holontermDrag <col,row,col,row> -holontermClick <col,row,count> (the selection is logged)
        // -holontermKey <up|down|left|right> presses Cmd and the arrow, -holontermKey n presses Cmd+N
        // -holontermScroll <lines> -holontermZoom <factor> -holontermSize <WxH> -holontermCompose <composition text>
        // -holontermSettings <path> uses that settings file, which is otherwise left alone during a capture
        // Runs them in the given order, 3 seconds apart, then quits
        IEnumerator DebugCapture()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-holontermShot") < 0) yield break;
            float delay = 3;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                string key = args[i], value = args[i + 1];
                if (!key.StartsWith("-holonterm") || key == "-holontermSettings") continue;
                if (key == "-holontermDelay") { delay = float.Parse(value); continue; } // seconds until the next action
                yield return new WaitForSeconds(delay);
                delay = 3;
                switch (key)
                {
                    case "-holontermType":
                        if (value.Length > 0) Focused?.Send(value);
                        Focused?.Send("\r");
                        break;
                    case "-holontermShot": ScreenCapture.CaptureScreenshot(value); break;
                    case "-holontermScroll": Focused?.Scroll(float.Parse(value)); break;
                    case "-holontermZoom": SetZoom(float.Parse(value)); break;
                    case "-holontermCompose": debugComposition = value; break;
                    case "-holontermKey":
                        HandleInput(new Event { type = EventType.KeyDown, command = Platform.Mac, control = !Platform.Mac,
                            shift = !Platform.Mac,
                            keyCode = value == "n" ? KeyCode.N : (KeyCode)Enum.Parse(typeof(KeyCode), value + "Arrow", true) });
                        break;
                    case "-holontermDrag":
                    case "-holontermClick":
                        DebugSelect(key == "-holontermDrag", Array.ConvertAll(value.Split(','), int.Parse));
                        break;
                    case "-holontermSize":
                        var wh = value.Split('x');
                        UnityEngine.Screen.SetResolution(int.Parse(wh[0]), int.Parse(wh[1]), false);
                        break;
                }
            }
            yield return new WaitForSeconds(2);
            Application.Quit();
        }
    }
}
