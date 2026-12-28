using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Holoterm.Core;
using UnityEngine;

namespace Holoterm
{
    public sealed partial class HolotermApp : MonoBehaviour
    {
        const float Margin = 1.25f; // ウィンドウの外に背景を見せる余白
        const float ResizeDelay = 0.15f;
        const float Spacing = 4;      // ウィンドウを開く奥行きの間隔 (基準の距離の何倍か)
        const float Inside = 0.92f;   // カメラをウィンドウから離す距離 (球体の半径の何倍か)。1 未満で球体の中になる
        const float BaseFov = 40;     // 間隔と浮かせる高さの基準にする視野角
        const float Lift = 0.25f;      // 移動中にカメラを浮かせて、ケーブルを見下ろす高さ

        /// <summary>開いた順。末尾が最前面でフォーカスを持つ。</summary>
        readonly List<TerminalWindow> windows = new List<TerminalWindow>();
        Vector2Int grid;
        float zoom = 1;           // Cmd +/- で変える文字の倍率
        Vector2Int screenSize;
        float resizeAt = -1;
        string composition = "";
        bool composing;           // このフレームか直前のフレームで変換中
        string debugComposition;
        readonly HashSet<TerminalWindow> replied = new HashSet<TerminalWindow>();
        TerminalWindow current; // 見ているウィンドウ
        Camera cam;
        Cyberspace space;
        float distance = 1, radius = 1, spacing = 1; // 直前のフレームの値
        Vector2 look, mouse; // 画面中央を 0 とした -1..1

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Holoterm").AddComponent<HolotermApp>();

        void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 4; // 傾いた細い線が途切れないようにする

            cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.008f, 0.012f, 0.035f);
            cam.fieldOfView = BaseFov;
            cam.farClipPlane = 20000;
            cam.allowHDR = false;
            cam.gameObject.AddComponent<PostFx>();
            space = new GameObject("Cyberspace").AddComponent<Cyberspace>();

            var integration = new ShellIntegration(Path.Combine(Application.persistentDataPath, "shell"));
            var root = NewWindow();
            screenSize = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            grid = CurrentGrid();
            Input.imeCompositionMode = IMECompositionMode.On;
            root.OpenLocalShell(grid.x, grid.y, integration);
            root.OpenRequested += OnOpenRequested;
            root.Settle();
            windows.Add(root);
            current = root;

            if (Debug.isDebugBuild) StartCoroutine(DebugCapture());
        }

        static TerminalWindow NewWindow() => new GameObject("TerminalWindow").AddComponent<TerminalWindow>();

        TerminalWindow Focused => current != null && !current.Closing ? current : windows.FindLast(w => !w.Closing);

        static TerminalWindow OpenAncestor(TerminalWindow w)
        {
            var a = w.Ancestor;
            while (a != null && a.Closing) a = a.Ancestor;
            return a;
        }

        // 同じ段の球体と重ならない位置。接続元の正面が空いていなければ、左右へランダムにずらす
        Vector2 FreeOffset(TerminalWindow parent, int level)
        {
            var offset = parent.Offset;
            for (int i = 0; i < 100 && windows.Exists(w => w.Level == level && (w.Offset - offset).magnitude < 2.3f); i++)
            {
                float side = UnityEngine.Random.value < 0.5f ? -1 : 1;
                float angle = UnityEngine.Random.Range(-25f, 25f) * Mathf.Deg2Rad;
                float length = UnityEngine.Random.Range(2.4f, 3.2f) + i * 0.1f; // 混んでいれば遠くへ
                offset = parent.Offset + new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            }
            return offset;
        }

        void OnOpenRequested(TerminalWindow parent, OpenRequest request)
        {
            if (!request.OpensShell())
            {
                // バックグラウンドの呼び出し元は返事を待っていない。送ると入力欄に打ち込まれる
                if (!request.Background) parent.Send(OpenRequest.Response(request.Id, "pass"));
                return;
            }
            var child = NewWindow();
            child.Level = parent.Level + 1;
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
                current = child; // 新しく開いた接続先を見に行く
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

        // 画面の 1 ピクセルがメッシュの何単位か。Retina 以外では文字を小さめにする
        float UnitsPerPixel => 1 / (zoom * (UnityEngine.Screen.dpi > 150 ? 0.8f : 0.5f));

        Vector2 ViewSize => new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height) * UnitsPerPixel;

        Vector2Int CurrentGrid() => TerminalWindow.GridFor(ViewSize / Margin);

        void FollowScreenSize()
        {
            var size = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            if (size != screenSize)
            {
                screenSize = size;
                resizeAt = Time.unscaledTime + ResizeDelay; // ドラッグ中は何度も変えない
            }
            if (resizeAt < 0 || Time.unscaledTime < resizeAt) return;
            resizeAt = -1;
            grid = CurrentGrid();
            foreach (var w in windows) w.Resize(grid.x, grid.y);
        }

        void SetZoom(float value)
        {
            zoom = Mathf.Clamp(value, 0.5f, 2.5f);
            resizeAt = Time.unscaledTime;
        }

        bool HandleZoom(Event e)
        {
            if (e.type != EventType.KeyDown || !e.command) return false;
            switch (e.keyCode)
            {
                // JIS キーボードの + は ; のキー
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
                // 閉じ始めた時点でラッパーに返事をして、親にフォーカスを戻す
                if (w.Closing && replied.Add(w))
                {
                    if (w.Connection == null)
                        windows.ForEach(child => { child.BeginClose(); child.Remove(); });
                    else if (!w.Background && w.Parent != null && !w.Parent.Closing)
                        w.Parent.Send(OpenRequest.Response(w.RequestId, w.ExitCode.ToString()));

                    // 見ているウィンドウが閉じたら接続元へ戻る。見ていないものは、そのまま消す
                    var next = OpenAncestor(w) ?? windows.Find(o => !o.Closing);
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

            // ウィンドウ全体が余白つきで収まるようにする。画面に合わせて桁数を決めるので、通常は 1 単位の表示サイズが一定になる
            var frame = Focused != null ? Focused.PixelSize : windows.Count > 0 ? windows[0].PixelSize : ViewSize;
            float height = Mathf.Max(ViewSize.y, Mathf.Max(frame.y, frame.x / cam.aspect) * 1.1f);

            // 球体は枠の飾り (外へ 30、奥へ 70) まで含めてぎりぎりの大きさ。
            // カメラはその中に置き、視野角を広げてウィンドウの見た目の大きさを保つ
            radius = new Vector3(frame.x / 2 + 30, frame.y / 2 + 30, 70).magnitude + 10;
            distance = radius * Inside;
            cam.fieldOfView = 2 * Mathf.Atan(height * 0.5f / distance) * Mathf.Rad2Deg;

            // マウスの位置に合わせて視点を少し回り込ませる
            // 文字を選択している間は視点を止めて、狙った位置がずれないようにする
            if (Focused == null || !Focused.Dragging) look = Vector2.Lerp(look, mouse, 1 - Mathf.Exp(-4 * Time.deltaTime));
            // 視野角が広いぶん遠近が強く出るので、回り込む角度はカメラが近いほど小さくする
            float baseDistance = height * 0.5f / Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad);
            float sway = Mathf.Min(1, distance / baseDistance);
            var rotation = Quaternion.Euler(-look.y * 3 * sway, look.x * 5 * sway, 0);

            var focused = Focused;
            spacing = Mathf.Max(baseDistance * Spacing, radius * 3);
            cam.farClipPlane = Mathf.Max(20000, spacing * 2);
            if (flight == null && focused != null) viewPoint = focused.CenterAt(spacing, radius);
            float viewLevel = viewPoint.z / spacing; // 移動中は段の間の値になる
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
            else if (!HandleZoom(e) && !HandleSwitch(e)) Focused?.HandleKey(e, composing);
        }

        // Cmd+Option と矢印で、ウィンドウを閉じずに移動する。↑ 接続先、↓ 接続元、←→ 同じ接続元の別の接続先
        bool HandleSwitch(Event e)
        {
            if (e.type != EventType.KeyDown || !e.command || !e.alt) return false;
            var from = Focused;
            if (from == null) return false;
            TerminalWindow to = null;
            switch (e.keyCode)
            {
                case KeyCode.UpArrow:
                    // 待っている接続、最後に見た接続、新しい接続の順に選ぶ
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
                    if (parent == null) break;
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

        // クリップボードは書き換えず、実際のマウス操作と同じ入口を通す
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

        // 開発ビルドの動作確認用: -holotermType <入力> -holotermShot <png>
        // -holotermDrag <桁,行,桁,行> -holotermClick <桁,行,回数> (選んだ内容はログに出す)
        // -holotermKey <up|down|left|right> は Cmd+Option と矢印を押す
        // -holotermScroll <行数> -holotermZoom <倍率> -holotermSize <幅x高さ> -holotermCompose <変換中の文字>
        // 指定した順に 3 秒おきに実行し、最後に終了する
        IEnumerator DebugCapture()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-holotermShot") < 0) yield break;
            float delay = 3;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                string key = args[i], value = args[i + 1];
                if (!key.StartsWith("-holoterm")) continue;
                if (key == "-holotermDelay") { delay = float.Parse(value); continue; } // 次の操作までの秒数
                yield return new WaitForSeconds(delay);
                delay = 3;
                switch (key)
                {
                    case "-holotermType":
                        if (value.Length > 0) Focused?.Send(value);
                        Focused?.Send("\r");
                        break;
                    case "-holotermShot": ScreenCapture.CaptureScreenshot(value); break;
                    case "-holotermScroll": Focused?.Scroll(float.Parse(value)); break;
                    case "-holotermZoom": SetZoom(float.Parse(value)); break;
                    case "-holotermCompose": debugComposition = value; break;
                    case "-holotermKey":
                        HandleInput(new Event { type = EventType.KeyDown, command = true, alt = true,
                            keyCode = (KeyCode)Enum.Parse(typeof(KeyCode), value + "Arrow", true) });
                        break;
                    case "-holotermDrag":
                    case "-holotermClick":
                        DebugSelect(key == "-holotermDrag", Array.ConvertAll(value.Split(','), int.Parse));
                        break;
                    case "-holotermSize":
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
