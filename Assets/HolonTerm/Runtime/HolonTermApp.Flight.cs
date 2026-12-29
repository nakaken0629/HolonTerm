using System;
using System.Collections;
using UnityEngine;

namespace HolonTerm
{
    // The order of movements when a window opens or closes
    public sealed partial class HolonTermApp
    {
        // Seconds per step. About 2 s in total when opening, about 1.2 s when returning
        const float SphereTime = 0.6f;    // the sphere appears or disappears
        const float CableTime = 0.7f;     // the cable connects or disconnects
        const float ApproachTime = 1.0f;  // up to outside the destination sphere
        const float RevealTime = 0.5f;    // stop outside and watch the window open inside
        const float EnterTime = 0.5f;     // into the sphere
        const float CloseTime = 0.5f;     // the connected window closes
        const float ReturnTime = 0.5f;    // back to the window it came from
        const float VisitTime = 0.7f;     // moving with Cmd+Option and the arrows
        const float Ghost = 0.85f;        // how much the near window fades while showing the sphere and cable

        Coroutine flight;
        Vector3 viewPoint; // the point the camera looks at. At rest, the center of a window
        float rise;      // 0..1: how far the camera is raised to look down

        // (sphere, cable and approach to outside the sphere, all at once) -> window appears -> enter the sphere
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

            // Now outside, so from here the cable is hidden once inside a sphere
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

        // Window closes -> move back without stopping. On the way the sphere disappears and the cable disconnects
        IEnumerator Return(TerminalWindow closed, TerminalWindow to)
        {
            float startRise = rise, startGhost = to.Ghosted;
            var start = viewPoint;
            float sphere = closed.SphereAmount, cable = closed.CableAmount;
            closed.CableReveal = 1; // show the cable all the way back
            yield return new WaitForSeconds(CloseTime);

            yield return Timeline(Mathf.Max(ReturnTime, SphereTime, CableTime), time =>
            {
                float move = Ease(time, ReturnTime);
                viewPoint = Vector3.Lerp(start, to.Center, move);
                to.Ghosted = Mathf.Lerp(startGhost, 0, move);
                rise = Mathf.Lerp(startRise, 0, move);
                if (closed == null) return; // destroyed once both the sphere and the cable are gone
                closed.SphereAmount = sphere * (1 - Ease(time, SphereTime));
                closed.CableAmount = cable * (1 - Ease(time, CableTime));
            });
            flight = null;
        }

        // A new root window: move there while its sphere appears and the window opens inside
        IEnumerator Appear(TerminalWindow to)
        {
            float startRise = rise;
            var start = viewPoint;
            to.Revealed = true;
            yield return Timeline(Mathf.Max(SphereTime, VisitTime), time =>
            {
                float move = Ease(time, VisitTime);
                to.SphereAmount = Ease(time, SphereTime);
                viewPoint = Vector3.Lerp(start, to.Center, move);
                rise = Mathf.Max(Mathf.Lerp(startRise, 0, move), Mathf.Sin(Mathf.PI * move));
            });
            flight = null;
        }

        // Move to a neighboring window without closing anything. The cables are shown on the way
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

        // Point where the camera stops, facing forward, outside the destination sphere. The whole sphere fits on screen
        Vector3 OutsideOf(TerminalWindow w) => w.Center + Vector3.forward * (distance - radius * 2.7f);

        /// <summary>When a new movement starts during another, finishes the windows that are not involved.</summary>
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

        /// <summary>Runs for seconds while passing the elapsed time. Used to start movements of different lengths together.</summary>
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
