using System;
using System.Collections;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Easing curves (formulas from easings.net) and a coroutine tween.</summary>
    public static class Ease
    {
        public static float Linear(float x) => x;
        public static float OutCubic(float x) => 1 - Mathf.Pow(1 - x, 3);
        public static float InCubic(float x) => x * x * x;
        public static float InOutSine(float x) => -(Mathf.Cos(Mathf.PI * x) - 1) / 2;

        public static float OutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2);
        }

        public static float OutElastic(float x)
        {
            const float c4 = 2 * Mathf.PI / 3;
            return x <= 0 ? 0 : x >= 1 ? 1 : Mathf.Pow(2, -10 * x) * Mathf.Sin((x * 10 - 0.75f) * c4) + 1;
        }

        /// <summary>Runs <paramref name="apply"/>(eased t) for <paramref name="duration"/> seconds.
        /// Unscaled time by default so UI motion survives timeScale 0.</summary>
        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease = null, bool unscaled = true)
        {
            ease ??= OutCubic;
            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(ease(1f));
        }

        public static IEnumerator Delay(float seconds, Action then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            then();
        }
    }

    /// <summary>
    /// Springy scale "juice" on any transform: Kick() adds velocity to a damped spring that pulls
    /// the scale back to the transform's rest scale, so repeated kicks never compound.
    /// </summary>
    public class Spring : MonoBehaviour
    {
        public float Stiffness = 320f, Damping = 14f;
        Vector3 rest;
        Vector2 offset, vel;
        bool active;

        public static Spring On(Transform t)
        {
            if (!t.TryGetComponent<Spring>(out var s))
            {
                s = t.gameObject.AddComponent<Spring>();
                s.rest = t.localScale;
            }
            return s;
        }

        /// <summary>Kick the scale. (x, y) are velocities in "scale per second"; positive grows.</summary>
        public static void Kick(Transform t, Vector2 v) => On(t).AddVelocity(v);

        /// <summary>Uniform pop, e.g. Pop(t, 4) ≈ a 20% overshoot.</summary>
        public static void Pop(Transform t, float strength = 4f) => Kick(t, new Vector2(strength, strength));

        /// <summary>Squash wide-and-flat, then rebound.</summary>
        public static void Squash(Transform t, float strength = 5f) => Kick(t, new Vector2(strength, -strength));

        // Caps so rapid repeated kicks (e.g. 10 taps a second) can't stack into a huge balloon.
        const float MaxSpeed = 9f, MinOffset = -0.35f, MaxOffset = 0.4f;

        public void AddVelocity(Vector2 v)
        {
            vel = Vector2.ClampMagnitude(vel + v, MaxSpeed);
            active = true;
        }

        public void SetRest(Vector3 s) { rest = s; if (!active) transform.localScale = s; }

        void Update()
        {
            if (!active) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            var acc = -Stiffness * offset - Damping * vel;
            vel += acc * dt;
            offset += vel * dt;
            offset = new Vector2(Mathf.Clamp(offset.x, MinOffset, MaxOffset), Mathf.Clamp(offset.y, MinOffset, MaxOffset));
            if (offset.sqrMagnitude < 1e-6f && vel.sqrMagnitude < 1e-4f)
            {
                offset = vel = Vector2.zero;
                active = false;
            }
            transform.localScale = new Vector3(rest.x * (1 + offset.x), rest.y * (1 + offset.y), rest.z);
        }
    }

    /// <summary>Shakes a stretched RectTransform's anchoredPosition, decaying over time.</summary>
    public class Shaker : MonoBehaviour
    {
        float amp, t;
        RectTransform rt;

        public static void Shake(RectTransform target, float amplitude = 14f)
        {
            if (!target.TryGetComponent<Shaker>(out var s)) s = target.gameObject.AddComponent<Shaker>();
            s.rt = target;
            s.amp = Mathf.Max(s.amp, amplitude);
        }

        void Update()
        {
            if (amp <= 0.01f) return;
            t += Time.unscaledDeltaTime;
            amp = Mathf.MoveTowards(amp, 0, Time.unscaledDeltaTime * amp * 7f + Time.unscaledDeltaTime * 4f);
            rt.anchoredPosition = amp <= 0.01f
                ? Vector2.zero
                : new Vector2(Mathf.Sin(t * 71f) * amp, Mathf.Cos(t * 53f) * amp * 0.7f);
        }
    }

    /// <summary>Idle life: a gentle sine bob (position) and optional sway (rotation).</summary>
    public class Bob : MonoBehaviour
    {
        public float Height = 6f, Period = 2f, Phase, SwayDegrees;
        RectTransform rt;
        Vector2 basePos;
        bool init;

        public static Bob On(Component c, float height = 6f, float period = 2f, float phase = 0f, float sway = 0f)
        {
            var b = c.gameObject.AddComponent<Bob>();
            b.Height = height; b.Period = period; b.Phase = phase; b.SwayDegrees = sway;
            return b;
        }

        void Update()
        {
            if (rt == null) rt = (RectTransform)transform;
            if (!init) { basePos = rt.anchoredPosition; init = true; }
            float a = (Time.unscaledTime / Period + Phase) * Mathf.PI * 2;
            rt.anchoredPosition = basePos + new Vector2(0, Mathf.Sin(a) * Height);
            if (SwayDegrees != 0) rt.localEulerAngles = new Vector3(0, 0, Mathf.Sin(a * 0.5f) * SwayDegrees);
        }
    }
}
