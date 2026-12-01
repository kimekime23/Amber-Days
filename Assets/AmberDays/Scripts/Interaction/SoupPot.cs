using System.Collections.Generic;
using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 스토브 위 수프 냄비. 마당에서 딴 호박·버섯을 들고 E → 냄비에 넣기(최대 3개),
    /// 빈손으로 E → 수프 끓이기(6초, 김·보글보글), 다 끓으면 E → 수프 뜨기(그릇을 들고 '먹기'로 먹음).
    /// 냄비는 SoupPot.Setup이 실행 시 스토브(FBX 또는 임시 화덕) 윗면 왼쪽에 만듦.
    /// </summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class SoupPot : MonoBehaviour, IInteractable
    {
        public const int MaxIngredients = 3;
        public float cookSeconds = 6f;

        readonly List<string> ingredients = new List<string>();
        bool cooking, ready;
        float cookT;
        Transform surface;
        Material surfaceMat;
        PropAnchor stand;

        static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>
        {
            { "pumpkin", new Color(0.93f, 0.56f, 0.2f) },
            { "mushroom", new Color(0.62f, 0.45f, 0.32f) },
        };

        void Start() => stand = InteractionUtil.Anchor(this, PropAnchor.Kind.KettleStand);

        Vector3 Stand => stand != null ? stand.transform.position : new Vector3(transform.position.x, 0f, transform.position.z + 0.7f);   // 주방은 뒷벽(-Z) → 방 쪽에 섬

        public Prompt? GetPrompt(PlayerController p)
        {
            var h = p.Held;
            if (cooking) return Prompt.Off("보글보글 끓는 중…");
            if (h != null)
            {
                if (!Colors.ContainsKey(h.type)) return null;
                if (ready) return Prompt.Off("수프부터 떠 가요");
                return ingredients.Count < MaxIngredients ? new Prompt($"냄비에 {h.displayName} 넣기") : Prompt.Off("냄비가 가득 찼어요");
            }
            if (ready) return new Prompt($"{SoupName()} 뜨기");
            return ingredients.Count > 0 ? new Prompt("수프 끓이기") : null;
        }

        public void Act(PlayerController p)
        {
            if (cooking) return;
            if (p.Held != null) Put(p);
            else if (ready) Ladle(p);
            else if (ingredients.Count > 0) Cook(p);
        }

        void Put(PlayerController p)
        {
            var a = new PlayerAction(0.9f) { to = Stand, face = transform.position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Put_Down));
            a.At(0.45f, () =>
            {
                var h = p.ReleaseHeld();
                if (h == null) return;
                ingredients.Add(h.type);
                Destroy(h.gameObject);
                Vfx.Smoke(transform.position + Vector3.up * 0.15f, new Color32(0xf2, 0xe8, 0xdc, 0xff), 0.12f, 0.6f, 0.5f, 0.06f, 0.5f);
                Tweens.Bump(transform);
                UpdateSurface(0f);
            });
            p.Run(a);
        }

        void Cook(PlayerController p)
        {
            cooking = true;
            cookT = 0f;
            var a = new PlayerAction(1.4f) { to = Stand, face = transform.position };
            a.At(0.1f, () => p.Play(PlayerAnimator.Action.Pour_Drink));
            p.Run(a);
        }

        void Ladle(PlayerController p)
        {
            var a = new PlayerAction(0.95f) { to = Stand, face = transform.position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pick_Up));
            a.At(0.42f, () =>
            {
                p.Give(HeldItem.Soup(SoupName(), SoupColor()));
                p.Happy(1.5f);
                SaveService.LogEvent("cook");
                Vfx.Sparkle(transform.position + Vector3.up * 0.3f);
                ingredients.Clear();
                ready = false;
                UpdateSurface(0f);
            });
            p.Run(a);
        }

        void Update()
        {
            if (!cooking) return;
            cookT += Time.deltaTime;
            float k = Mathf.Clamp01(cookT / cookSeconds);
            UpdateSurface(k);
            if (Random.value < Time.deltaTime * (2f + 6f * k))
                Vfx.Steam(transform.position + Vector3.up * 0.2f, 0.08f, 1.4f, 0.5f, Random.Range(0.5f, 1f), 0.06f);
            if (surface != null) surface.localPosition = new Vector3(0f, SurfaceY + Mathf.Sin(Time.time * 18f) * 0.004f * k, 0f);
            if (cookT >= cookSeconds)
            {
                cooking = false;
                ready = true;
                for (int i = 0; i < 6; i++) Vfx.Steam(transform.position + Vector3.up * 0.25f, 0.1f, 1.8f, 0.6f, Random.Range(0.8f, 1.3f), 0.05f);
            }
        }

        const float SurfaceY = 0.13f;

        void UpdateSurface(float cook)
        {
            if (surface == null) return;
            bool any = ingredients.Count > 0;
            surface.gameObject.SetActive(any);
            if (!any) return;
            // 재료가 많을수록 국물이 높아지고, 끓을수록 재료 색이 진해짐(처음엔 맑은 물)
            surface.localPosition = new Vector3(0f, SurfaceY - 0.03f * (MaxIngredients - ingredients.Count) / MaxIngredients, 0f);
            var water = new Color(0.75f, 0.82f, 0.85f);
            surfaceMat.SetColor("_BaseColor", Color.Lerp(water, SoupColor(), ready ? 1f : 0.25f + 0.75f * cook));
        }

        Color SoupColor()
        {
            if (ingredients.Count == 0) return Color.white;
            var c = Color.black;
            foreach (var i in ingredients) c += Colors.TryGetValue(i, out var x) ? x : Color.gray;
            return c / ingredients.Count;
        }

        string SoupName()
        {
            bool pk = ingredients.Contains("pumpkin"), ms = ingredients.Contains("mushroom");
            return pk && ms ? "호박버섯 수프" : pk ? "호박 수프" : ms ? "버섯 수프" : "수프";
        }

        // ------------------------------------------------------------ setup

        /// <summary>오두막: 스토브 윗면(주전자 옆)에 냄비와 상호작용 지점을 만듦. 이미 있으면 그대로.</summary>
        public static void Setup()
        {
            if (FindFirstObjectByType<SoupPot>() != null) return;
            var kettle = FindObjectsByType<PropAnchor>(FindObjectsSortMode.None).FirstOrDefault(a => a.kind == PropAnchor.Kind.Kettle);
            if (kettle == null) return;
            // 스토브 몸체: FBX 래퍼 → 없으면 임시 화덕 부품
            Bounds? stove = null;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var n = r.transform.parent != null ? r.transform.parent.name : "";
                if (!r.gameObject.activeInHierarchy) continue;
                if (r.name.Contains("vintage_kitchen_stove") || n.Contains("vintage_kitchen_stove") || r.name == "StoveTop")
                {
                    if (stove == null) stove = r.bounds;
                    else { var b = stove.Value; b.Encapsulate(r.bounds); stove = b; }
                }
            }
            var k = kettle.transform.position;
            var pos = stove.HasValue
                ? new Vector3(stove.Value.center.x - stove.Value.extents.x * 0.4f, k.y, k.z)   // 주전자 반대쪽(-X) 화구
                : k + new Vector3(-0.35f, 0f, 0f);
            // 주전자와 겹치면 더 벌림
            if (Mathf.Abs(pos.x - k.x) < 0.28f) pos.x = k.x - 0.3f;

            var go = new GameObject("SoupPot");
            go.transform.SetParent(kettle.transform.parent, true);
            go.transform.position = pos;
            var iron = ProcMesh.Lit(new Color32(0x3b, 0x34, 0x30, 0xff), 0.35f);
            ProcMesh.Primitive(PrimitiveType.Cylinder, "Pot", go.transform, new Vector3(0f, 0.075f, 0f), new Vector3(0.26f, 0.075f, 0.26f), iron);
            ProcMesh.MeshObject("Rim", ProcMesh.Torus(0.13f, 0.012f, 24, 6), iron, go.transform).transform.localPosition = new Vector3(0f, 0.15f, 0f);
            foreach (var dx in new[] { -0.15f, 0.15f })
                ProcMesh.Primitive(PrimitiveType.Cube, "Handle", go.transform, new Vector3(dx, 0.12f, 0f), new Vector3(0.05f, 0.02f, 0.03f), iron);
            var pot = go.AddComponent<SoupPot>();
            var s = ProcMesh.Primitive(PrimitiveType.Cylinder, "Broth", go.transform, new Vector3(0f, SurfaceY, 0f), new Vector3(0.235f, 0.003f, 0.235f), ProcMesh.Lit(Color.white, 0.7f), false);
            pot.surface = s.transform;
            pot.surfaceMat = s.GetComponent<Renderer>().sharedMaterial;
            s.SetActive(false);
            var ip = go.AddComponent<InteractionPoint>();
            ip.targetName = "soup_pot";
            ip.reach = 1.3f;
            ip.markerHeight = 0.5f;
            FindFirstObjectByType<PlayerInteractor>()?.Refresh();
        }
    }
}
