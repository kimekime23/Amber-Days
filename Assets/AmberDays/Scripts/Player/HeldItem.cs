using AmberDays.World;
using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// 들고 있는 아이템(scene_layout.json items): 장작(양손), 고양이 간식, 꼬치 음식 3종(구우면 raw→cooked 색).
    /// 모양은 실행 중에 기본 도형으로 만듦. 한 손 아이템은 오른손 소켓(+Y = 손 앞), 양손은 가슴 앞 소켓.
    /// </summary>
    public class HeldItem : MonoBehaviour
    {
        public string type;
        public string displayName;
        public int hands = 1;
        public bool cooked;
        public float roastSeconds;
        public Color rawColor, cookedColor;

        public Transform food;
        public Transform stick;
        Material foodMat;

        public bool IsFood => roastSeconds > 0f;
        public bool IsRawFood => IsFood && !cooked;

        public static HeldItem Create(string type, ItemData def)
        {
            var go = new GameObject("Held_" + type);
            var h = go.AddComponent<HeldItem>();
            h.type = type;
            h.displayName = def?.name ?? type;
            h.hands = def?.hands ?? 1;
            h.roastSeconds = def?.roastSeconds ?? 0f;
            h.rawColor = LayoutMath.Hex(def?.rawColor, Color.white);
            h.cookedColor = LayoutMath.Hex(def?.cookedColor, Color.white);
            h.Build();
            return h;
        }

        void Build()
        {
            var t = transform;
            switch (type)
            {
                case "log":
                {
                    var m = ProcMesh.Primitive(PrimitiveType.Cylinder, "Log", t, Vector3.zero, new Vector3(0.22f, 0.31f, 0.22f), ProcMesh.Lit(new Color32(0x8a, 0x5a, 0x3c, 0xff)));
                    m.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    break;
                }
                case "treat":
                {
                    var c = new Color32(0xd9, 0x8a, 0x4a, 0xff);
                    ProcMesh.Primitive(PrimitiveType.Sphere, "Fish", t, new Vector3(0f, 0.05f, 0.02f), new Vector3(0.045f, 0.135f, 0.068f), ProcMesh.Lit(c));
                    var tail = ProcMesh.Primitive(PrimitiveType.Cube, "Tail", t, new Vector3(0f, -0.03f, 0.02f), new Vector3(0.01f, 0.04f, 0.05f), ProcMesh.Lit(c));
                    tail.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
                    break;
                }
                default:
                {
                    // 꼬치: 손 앞쪽(+Y)으로 막대, 끝에 음식
                    stick = new GameObject("Stick").transform;
                    stick.SetParent(t, false);
                    ProcMesh.Primitive(PrimitiveType.Cylinder, "Skewer", stick, new Vector3(0f, 0.2f, 0f), new Vector3(0.014f, 0.27f, 0.014f), ProcMesh.Lit(new Color32(0xb8, 0x87, 0x5a, 0xff)));
                    foodMat = ProcMesh.Lit(rawColor);
                    var shape = type == "marshmallow" ? PrimitiveType.Cylinder : PrimitiveType.Sphere;
                    var size = type == "sweetpotato" ? new Vector3(0.1f, 0.18f, 0.09f)
                        : type == "chestnut" ? new Vector3(0.09f, 0.08f, 0.075f)
                        : new Vector3(0.075f, 0.03f, 0.075f);
                    var f = ProcMesh.Primitive(shape, "Food", stick, new Vector3(0f, 0.42f, 0f), size, foodMat);
                    food = f.transform;
                    break;
                }
            }
        }

        public void SetCookProgress(float k)
        {
            if (foodMat != null) foodMat.SetColor("_BaseColor", Color.Lerp(rawColor, cookedColor, Mathf.Clamp01(k)));
        }

        public void MarkCooked()
        {
            cooked = true;
            SetCookProgress(1f);
        }
    }
}
