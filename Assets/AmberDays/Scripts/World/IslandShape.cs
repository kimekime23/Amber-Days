using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 바깥 정원 섬 모양. 프로토타입 Rg(a)=12.3+.9sin(3a+1)+.6sin(5a+2.2)+.3sin(9a), 중심 three(-1.2,-1.6).
    /// Unity는 x가 반전돼 중심 (1.2,-1.6), 각도 a → -a.
    /// </summary>
    public static class IslandShape
    {
        public static readonly Vector2 Center = new Vector2(1.2f, -1.6f);

        public static float Radius(float a) =>
            12.3f + 0.9f * Mathf.Sin(-3f * a + 1f) + 0.6f * Mathf.Sin(-5f * a + 2.2f) + 0.3f * Mathf.Sin(-9f * a);

        public static float AngleOf(float x, float z) => Mathf.Atan2(x - Center.x, z - Center.y);

        public static Vector3 Point(float a, float r, float y) =>
            new Vector3(Center.x + Mathf.Sin(a) * r, y, Center.y + Mathf.Cos(a) * r);

        public static bool Inside(float x, float z, float margin) =>
            new Vector2(x - Center.x, z - Center.y).magnitude < Radius(AngleOf(x, z)) - margin;
    }
}
