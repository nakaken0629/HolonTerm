using System;
using System.Collections;
using UnityEngine;

namespace Holoterm
{
    // ウィンドウを開く・閉じるときの移動の順番
    public sealed partial class HolotermApp
    {
        // 各手順の秒数。合計は開くときが約 2 秒、戻るときが約 1.2 秒
        const float SphereTime = 0.6f;    // 球体が現れる・なくなる
        const float CableTime = 0.7f;     // ケーブルがつながる・切れる
        const float ApproachTime = 1.0f;  // 移動先の球体の外まで
        const float RevealTime = 0.5f;    // 外で止まって、中のウィンドウが開くのを見る
        const float EnterTime = 0.5f;     // 球体の中へ
        const float CloseTime = 0.5f;     // 接続先のウィンドウが閉じる
        const float ReturnTime = 0.5f;    // 移動元まで戻る
        const float VisitTime = 0.7f;     // Cmd+Option+↑/↓ で移動する
        const float Ghost = 0.85f;        // 球体やケーブルを見せる間、手前のウィンドウを薄くする割合

        Coroutine flight;
        Vector3 viewPoint; // カメラが見ている点。止まっているときはウィンドウの中心
        float rise;      // 0..1: カメラを浮かせて見下ろす度合い

        // (移動先の球体・ケーブル・球体の外までの移動を同時に) → ウィンドウ表示 → 球体の中へ
        IEnumerator Open(TerminalWindow from, TerminalWindow to)
        {
            float startRise = rise, startGhost = from.Ghosted;
            var start = viewPoint;
            to.CableReveal = 1;
            yield return Timeline(Mathf.Max(SphereTime, CableTime, ApproachTime), time =>
            {
                float appear = Ease(time, SphereTime);
                from.Ghosted = Mathf.Lerp(startGhost, Ghost, appear);
                rise = Mathf.Lerp(startRise, 1, appear);
                to.SphereAmount = appear;
                to.CableAmount = Ease(time, CableTime);
                viewPoint = Vector3.Lerp(start, OutsideOf(to), Ease(time, ApproachTime));
            });

            // 外に出たので、ここからは球体の中に入るとケーブルが隠れる
            to.CableReveal = 0;
            to.Revealed = true;
            from.Ghosted = 0;
            yield return new WaitForSeconds(RevealTime);

            var outside = viewPoint;
            yield return Tween(EnterTime, t =>
            {
                viewPoint = Vector3.Lerp(outside, to.Center, t);
                rise = 1 - t;
            });
            flight = null;
        }

        // ウィンドウが閉じる → 移動元まで止まらずに戻る。戻りながら球体がなくなり、ケーブルが切れる
        IEnumerator Return(TerminalWindow closed, TerminalWindow to)
        {
            float startRise = rise, startGhost = to.Ghosted;
            var start = viewPoint;
            float sphere = closed.SphereAmount, cable = closed.CableAmount;
            closed.CableReveal = 1; // 戻る間はずっとケーブルを見せる
            yield return new WaitForSeconds(CloseTime);

            yield return Timeline(Mathf.Max(ReturnTime, SphereTime, CableTime), time =>
            {
                float move = Ease(time, ReturnTime);
                viewPoint = Vector3.Lerp(start, to.Center, move);
                to.Ghosted = Mathf.Lerp(startGhost, 0, move);
                rise = Mathf.Lerp(startRise, 0, move);
                if (closed == null) return; // 球体とケーブルがなくなった時点で破棄される
                closed.SphereAmount = sphere * (1 - Ease(time, SphereTime));
                closed.CableAmount = cable * (1 - Ease(time, CableTime));
            });
            flight = null;
        }

        // ウィンドウを閉じずに、隣のウィンドウへ移動する。移動中はケーブルを見せる
        IEnumerator Visit(TerminalWindow to)
        {
            float startRise = rise;
            var start = viewPoint;
            foreach (var w in windows) w.CableReveal = 1;
            yield return Tween(VisitTime, t =>
            {
                viewPoint = Vector3.Lerp(start, to.Center, t);
                rise = Mathf.Max(Mathf.Lerp(startRise, 0, t), Mathf.Sin(Mathf.PI * t));
            });
            foreach (var w in windows) w.CableReveal = 0;
            flight = null;
        }

        // 移動先の球体の外で正面を向いて止まる点。球体全体が画面に収まる距離にする
        Vector3 OutsideOf(TerminalWindow w) => w.Center + Vector3.forward * (distance - radius * 2.7f);

        /// <summary>移動の途中で次の移動が始まるときは、関係のないウィンドウを完了した状態にする。</summary>
        void Fly(TerminalWindow subject, IEnumerator sequence)
        {
            if (flight != null) StopCoroutine(flight);
            foreach (var w in windows)
            {
                if (w == subject) continue;
                if (w.Closing) w.Remove();
                else w.Settle();
            }
            flight = StartCoroutine(sequence);
        }

        /// <summary>経過時間を渡しながら seconds 秒進める。長さの違う動きを同時に始めるのに使う。</summary>
        static IEnumerator Timeline(float seconds, Action<float> apply)
        {
            for (float time = 0; time < seconds; time += Time.deltaTime)
            {
                apply(time);
                yield return null;
            }
            apply(seconds);
        }

        static float Ease(float time, float seconds) => Mathf.SmoothStep(0, 1, time / seconds);

        static IEnumerator Tween(float seconds, Action<float> apply) =>
            Timeline(seconds, time => apply(Ease(time, seconds)));
    }
}
