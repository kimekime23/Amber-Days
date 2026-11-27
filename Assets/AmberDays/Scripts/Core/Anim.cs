using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberDays
{
    /// <summary>프로토타입의 보간 함수(ease, env, damp, angDamp).</summary>
    public static class Anim
    {
        public static float Ease(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;

        /// <summary>a~b 동안 0→1, c~d 동안 1→0 (사다리꼴 포락선).</summary>
        public static float Env(float t, float a, float b, float c, float d) =>
            t < a ? 0f : t < b ? Ease((t - a) / (b - a)) : t < c ? 1f : t < d ? 1f - Ease((t - c) / (d - c)) : 0f;

        public static float Damp(float a, float b, float lambda, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-lambda * dt));
        public static Vector3 Damp(Vector3 a, Vector3 b, float lambda, float dt) => Vector3.Lerp(a, b, 1f - Mathf.Exp(-lambda * dt));

        /// <summary>각도(도) 지수 감쇠, 최단 방향으로.</summary>
        public static float AngDamp(float a, float b, float lambda, float dt) =>
            a + Mathf.DeltaAngle(a, b) * (1f - Mathf.Exp(-lambda * dt));

        public static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>간단한 시간 기반 트윈(프로토타입 tween). 씬에 자동으로 하나 생김.</summary>
    public class Tweens : MonoBehaviour
    {
        class Item { public float t, dur; public Action<float> fn; public Action end; }

        static Tweens instance;
        readonly List<Item> items = new List<Item>();

        public static void Run(float duration, Action<float> fn, Action end = null)
        {
            if (instance == null) instance = new GameObject("[Tweens]").AddComponent<Tweens>();
            instance.items.Add(new Item { dur = Mathf.Max(0.0001f, duration), fn = fn, end = end });
        }

        void Update()
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                it.t += Time.deltaTime;
                float k = Mathf.Min(1f, it.t / it.dur);
                it.fn?.Invoke(k);
                if (k >= 1f)
                {
                    items.RemoveAt(i);
                    it.end?.Invoke();
                }
            }
        }

        /// <summary>통 하고 눌렸다 튀어 오르는 반응(프로토타입 bump).</summary>
        public static void Bump(Transform t)
        {
            if (t == null) return;
            var s0 = t.localScale;
            Run(0.4f, k =>
            {
                float s = Mathf.Sin(k * Mathf.PI);
                t.localScale = new Vector3(s0.x * (1f + s * 0.18f), s0.y * (1f - s * 0.12f), s0.z * (1f + s * 0.18f));
            }, () => t.localScale = s0);
        }
    }
}
