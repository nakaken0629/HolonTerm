using System;
using System.Collections;
using UnityEngine;

namespace Holoterm
{
    public sealed class HolotermApp : MonoBehaviour
    {
        TerminalWindow window;
        Camera cam;
        Vector2 look, mouse; // 画面中央を 0 とした -1..1
        float openness;      // 0: 閉じている / 1: 開ききった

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

            window = new GameObject("TerminalWindow").AddComponent<TerminalWindow>();
            window.Open(100, 30);

            if (Debug.isDebugBuild) StartCoroutine(DebugCapture());
        }

        void Update()
        {
            Animate();

            // ウィンドウ全体が余白つきで収まる距離にカメラを置く
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = Mathf.Max(window.PixelSize.y, window.PixelSize.x / cam.aspect) * 1.34f;
            float distance = height * 0.5f / tan;

            // マウスの位置に合わせて視点を少し回り込ませる
            look = Vector2.Lerp(look, mouse, 1 - Mathf.Exp(-4 * Time.deltaTime));
            var rotation = Quaternion.Euler(-look.y * 3, look.x * 5, 0);
            cam.transform.SetPositionAndRotation(rotation * new Vector3(0, 0, -distance), rotation);
        }

        void Animate()
        {
            openness = Mathf.MoveTowards(openness, window.Exited ? 0 : 1, Time.deltaTime / (window.Exited ? 0.35f : 0.7f));
            if (window.Exited && openness <= 0) Application.Quit();

            // 横線が伸びてから縦に開く。閉じるときは逆順
            float wide = Mathf.SmoothStep(0, 1, openness / 0.45f);
            float tall = Mathf.SmoothStep(0, 1, (openness - 0.45f) / 0.55f);
            var t = window.transform;
            t.localScale = new Vector3(wide, Mathf.Lerp(0.006f, 1, tall), 1);

            // 漂う動き。文字が読みにくくならないよう小さく抑える
            float time = Time.time;
            t.localPosition = new Vector3(0, Mathf.Sin(time * 0.9f) * 7, 0);
            t.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.53f) * 1.1f, Mathf.Sin(time * 0.37f) * 2.2f, 0);
        }

        void OnGUI()
        {
            if (window == null) return;
            var e = Event.current;
            if (e.isMouse || e.type == EventType.Repaint)
            {
                var p = e.mousePosition;
                bool inside = p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height;
                mouse = inside ? new Vector2(p.x / Screen.width * 2 - 1, 1 - p.y / Screen.height * 2) : Vector2.zero;
            }
            window.HandleKey(e);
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
