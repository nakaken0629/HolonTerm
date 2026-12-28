using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Holoterm.Core;
using UnityEngine;

namespace Holoterm
{
    public sealed class HolotermApp : MonoBehaviour
    {
        const int Cols = 100, Rows = 30;

        /// <summary>開いた順。末尾が最前面でフォーカスを持つ。</summary>
        readonly List<TerminalWindow> windows = new List<TerminalWindow>();
        Vector2 frameSize;
        readonly HashSet<TerminalWindow> replied = new HashSet<TerminalWindow>();
        Camera cam;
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
            cam.fieldOfView = 40;
            cam.farClipPlane = 20000;
            cam.allowHDR = false;
            cam.gameObject.AddComponent<PostFx>();
            new GameObject("Cyberspace").AddComponent<Cyberspace>();

            var integration = new ShellIntegration(Path.Combine(Application.persistentDataPath, "shell"));
            var root = NewWindow();
            root.OpenLocalShell(Cols, Rows, integration);
            root.OpenRequested += OnOpenRequested;
            Add(root);
            frameSize = root.PixelSize;

            if (Debug.isDebugBuild) StartCoroutine(DebugCapture());
        }

        static TerminalWindow NewWindow() => new GameObject("TerminalWindow").AddComponent<TerminalWindow>();

        TerminalWindow Focused => windows.FindLast(w => !w.Closing);

        void Add(TerminalWindow window)
        {
            windows.Add(window);
            Restack();
        }

        void Restack()
        {
            int depth = 0;
            for (int i = windows.Count - 1; i >= 0; i--)
                windows[i].SetDepth(windows[i].Closing ? 0 : depth++);
        }

        void OnOpenRequested(TerminalWindow parent, OpenRequest request)
        {
            if (!request.OpensShell())
            {
                parent.Send(OpenRequest.Response(request.Id, "pass"));
                return;
            }
            var child = NewWindow();
            try
            {
                child.OpenConnection(Cols, Rows, parent, request);
                Add(child);
            }
            catch (InvalidOperationException e)
            {
                Debug.LogException(e);
                Destroy(child.gameObject);
                parent.Send(OpenRequest.Response(request.Id, "pass"));
            }
        }

        void Update()
        {
            foreach (var w in windows.ToArray())
            {
                // 閉じ始めた時点でラッパーに返事をして、親にフォーカスを戻す
                if (w.Closing && replied.Add(w))
                {
                    if (w.Parent != null && !w.Parent.Closing)
                        w.Parent.Send(OpenRequest.Response(w.Origin.Id, w.ExitCode.ToString()));
                    else if (w.Parent == null)
                        windows.ForEach(child => child.BeginClose());
                    Restack();
                }
                if (w.Gone)
                {
                    windows.Remove(w);
                    replied.Remove(w);
                    Destroy(w.gameObject);
                }
            }
            if (windows.Count == 0) Application.Quit();

            // ウィンドウ全体が余白つきで収まる距離にカメラを置く
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = Mathf.Max(frameSize.y, frameSize.x / cam.aspect) * 1.34f;
            float distance = height * 0.5f / tan;

            // マウスの位置に合わせて視点を少し回り込ませる
            look = Vector2.Lerp(look, mouse, 1 - Mathf.Exp(-4 * Time.deltaTime));
            var rotation = Quaternion.Euler(-look.y * 3, look.x * 5, 0);
            cam.transform.SetPositionAndRotation(rotation * new Vector3(0, 0, -distance), rotation);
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
            Focused?.HandleKey(e);
        }

        // 開発ビルドの動作確認用: -holotermType <入力> (複数可) -holotermShot <png> (複数可)
        // 指定した順に 3 秒おきに実行し、最後に終了する
        IEnumerator DebugCapture()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-holotermShot") < 0) yield break;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                bool type = args[i] == "-holotermType", shot = args[i] == "-holotermShot";
                if (!type && !shot) continue;
                yield return new WaitForSeconds(3);
                if (type) Focused?.Send(args[i + 1].Length == 0 ? "\r" : args[i + 1]);
                if (type && args[i + 1].Length > 0) Focused?.Send("\r");
                if (shot) ScreenCapture.CaptureScreenshot(args[i + 1]);
            }
            yield return new WaitForSeconds(2);
            Application.Quit();
        }
    }
}
