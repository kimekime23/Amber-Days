using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// 눈 깜빡임과 기본 표정. 블렌드셰이프: Blink_L, Blink_R, Blink, Eyes_Happy, Eyes_Sleepy,
    /// Mouth_Smile, Mouth_Open, Mouth_Happy (0~100).
    /// 클립이 표정을 직접 애니메이트하므로, 여기서는 LateUpdate에서 max(클립 값, 스크립트 값)으로 덧씌움.
    /// </summary>
    public class CharacterFace : MonoBehaviour
    {
        public enum Expression { Neutral, Smile, Happy, Sleepy, Surprised }

        public SkinnedMeshRenderer face;
        public bool autoBlink = true;
        public Vector2 blinkInterval = new Vector2(2.2f, 5.0f);
        public float blinkDuration = 0.16f;

        int blink = -1, happy = -1, sleepy = -1, smile = -1, mouthOpen = -1, mouthHappy = -1;
        float nextBlink, blinkT = -1f;
        Expression target = Expression.Neutral;
        float exprWeight;

        void Awake()
        {
            if (face == null) face = GetComponentInChildren<SkinnedMeshRenderer>();
            var m = face ? face.sharedMesh : null;
            if (m == null) return;
            blink = m.GetBlendShapeIndex("Blink");
            happy = m.GetBlendShapeIndex("Eyes_Happy");
            sleepy = m.GetBlendShapeIndex("Eyes_Sleepy");
            smile = m.GetBlendShapeIndex("Mouth_Smile");
            mouthOpen = m.GetBlendShapeIndex("Mouth_Open");
            mouthHappy = m.GetBlendShapeIndex("Mouth_Happy");
            ScheduleBlink();
        }

        void ScheduleBlink() => nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);

        public void SetExpression(Expression e) => target = e;

        void LateUpdate()
        {
            if (face == null) return;
            exprWeight = Mathf.MoveTowards(exprWeight, target == Expression.Neutral ? 0f : 1f, Time.deltaTime * 5f);

            float b = 0f;
            if (autoBlink)
            {
                if (blinkT < 0f && Time.time >= nextBlink) blinkT = 0f;
                if (blinkT >= 0f)
                {
                    blinkT += Time.deltaTime;
                    float u = blinkT / blinkDuration;
                    b = u < 0.5f ? u * 2f : Mathf.Max(0f, 2f - u * 2f);
                    if (u >= 1f) { blinkT = -1f; ScheduleBlink(); }
                }
            }
            // 이미 눈을 감거나 웃는 클립이면 깜빡임을 덧씌우지 않음
            if (happy >= 0 && face.GetBlendShapeWeight(happy) > 30f) b = 0f;
            Max(blink, b * 100f);

            switch (target)
            {
                case Expression.Smile: Max(smile, exprWeight * 100f); break;
                case Expression.Happy: Max(happy, exprWeight * 100f); Max(mouthHappy, exprWeight * 70f); break;
                case Expression.Sleepy: Max(sleepy, exprWeight * 100f); break;
                case Expression.Surprised: Max(mouthOpen, exprWeight * 100f); break;
            }
        }

        void Max(int index, float w)
        {
            if (index < 0) return;
            if (w > face.GetBlendShapeWeight(index)) face.SetBlendShapeWeight(index, w);
        }
    }
}
