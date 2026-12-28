using System;
using System.Collections;
using UnityEngine;

namespace Holoterm
{
    public sealed class HolotermApp : MonoBehaviour
    {
        TerminalWindow window;
        Camera cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Holoterm").AddComponent<HolotermApp>();

        void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;

            cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.008f, 0.012f, 0.035f);
            cam.fieldOfView = 40;
            cam.farClipPlane = 10000;

            window = new GameObject("TerminalWindow").AddComponent<TerminalWindow>();
            window.Open(100, 30);

            if (Debug.isDebugBuild) StartCoroutine(DebugCapture());
        }

        void Update()
        {
            // ウィンドウ全体が余白つきで収まる距離にカメラを置く
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = Mathf.Max(window.PixelSize.y, window.PixelSize.x / cam.aspect) * 1.18f;
            cam.transform.position = new Vector3(0, 0, -height * 0.5f / tan);

            if (window.Exited) Application.Quit();
        }

        void OnGUI()
        {
            if (window != null) window.HandleKey(Event.current);
        }

        // 開発ビルドの動作確認用: -holotermType <コマンド> -holotermShot <png>
        IEnumerator DebugCapture()
        {
            var args = Environment.GetCommandLineArgs();
            int shot = Array.IndexOf(args, "-holotermShot");
            if (shot < 0 || shot + 1 >= args.Length) yield break;
            yield return new WaitForSeconds(3);
            int type = Array.IndexOf(args, "-holotermType");
            if (type >= 0 && type + 1 < args.Length) window.Send(args[type + 1] + "\r");
            yield return new WaitForSeconds(3);
            ScreenCapture.CaptureScreenshot(args[shot + 1]);
            yield return new WaitForSeconds(2);
            Application.Quit();
        }
    }
}
