using System.Collections;
using System.Collections.Generic;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 마당 호박·버섯 하나(채집 지점). E → 줍기 동작, 0.42초에 모델이 사라지고 같은 모양을 손에 듦(호박은 양손).
    /// 서 있는 동안은 둥근 장애물(CottageYardPath), 따면 빠지고 regrowSeconds 뒤 다시 자람(플레이어가 붙어 있으면 잠깐 미룸).
    /// YardHarvest.Setup이 실행 시 마당 소품(GardenProps)에 붙임 — 씬을 다시 만들 필요 없음.
    /// </summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class HarvestNode : MonoBehaviour, IInteractable
    {
        public string itemType = "pumpkin";
        public string displayName = "호박";
        public int hands = 2;
        [Tooltip("손에 들 때 가장 긴 변 길이(m)")]
        public float holdSize = 0.34f;
        public float radius = 0.3f;
        public float regrowSeconds = 90f;
        public Transform visual;

        bool grown = true;
        float regrowAt;
        Vector3 post;

        static CottageYardPath Area => CollisionWorld.Area as CottageYardPath;

        void Start()
        {
            post = new Vector3(transform.position.x, transform.position.z, radius);
            Area?.AddPost(post);
        }

        public Prompt? GetPrompt(PlayerController p) =>
            grown && p.Held == null && p.Seat == null ? new Prompt($"{displayName} 따기") : (Prompt?)null;

        public void Act(PlayerController p)
        {
            if (!grown || p.Held != null) return;
            var a = new PlayerAction(0.95f) { face = transform.position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pick_Up));
            a.At(0.42f, () => Pick(p));
            p.Run(a);
        }

        void Pick(PlayerController p)
        {
            if (!grown) return;
            var top = transform.position + Vector3.up * 0.25f;
            p.Give(HeldItem.FromModel(itemType, displayName, hands, visual, holdSize));
            grown = false;
            visual.gameObject.SetActive(false);
            Area?.RemovePost(post);
            for (int i = 0; i < 4; i++) Vfx.Smoke(top, new Color32(0xe8, 0xd8, 0xb8, 0xff), 0.14f, 0.6f, 0.5f, 0.12f, 0.4f);
            Vfx.Sparkle(top);
            SaveService.LogEvent("harvest");
            regrowAt = Time.time + regrowSeconds;
        }

        void Update()
        {
            if (grown || Time.time < regrowAt) return;
            var pl = PlayerController.Instance;
            if (pl != null && (pl.Position - transform.position).sqrMagnitude < (radius + 0.6f) * (radius + 0.6f))
            {
                regrowAt = Time.time + 3f;
                return;
            }
            grown = true;
            visual.gameObject.SetActive(true);
            Area?.AddPost(post);
            StartCoroutine(Grow());
        }

        IEnumerator Grow()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
            {
                visual.localScale = Vector3.one * Mathf.SmoothStep(0.1f, 1f, t);
                yield return null;
            }
            visual.localScale = Vector3.one;
        }
    }

    /// <summary>오두막 마당 소품을 실행 시 채집 지점·장애물로 만듦(PlayerController.Start에서 한 번).</summary>
    public static class YardHarvest
    {
        public static void Setup()
        {
            var layout = GameObject.Find("[Layout]");
            if (layout == null) return;
            var area = CollisionWorld.Area as CottageYardPath;
            int made = 0, stones = 0;

            var garden = FindDeep(layout.transform, "GardenProps");
            if (garden != null)
            {
                var kids = new List<Transform>();
                foreach (Transform c in garden) kids.Add(c);
                for (int i = 0; i < kids.Count; i++)
                {
                    var k = kids[i];
                    if (k.GetComponentInParent<HarvestNode>() != null) continue;
                    if (k.name == "Pumpkin")
                    {
                        var parts = new List<Transform> { k };
                        if (i + 1 < kids.Count && kids[i + 1].name == "PumpkinStem") parts.Add(kids[i + 1]);
                        Make(garden, parts, "pumpkin", "호박", 2, 0.34f);
                        made++;
                    }
                    else if (k.name == "Mushroom")
                    {
                        Make(garden, new List<Transform> { k }, "mushroom", "버섯", 1, 0.22f);
                        made++;
                    }
                }
            }

            // 가장자리 돌: 둥근 장애물만
            var rim = FindDeep(layout.transform, "RimStones");
            if (rim != null && area != null)
                foreach (Transform s in rim)
                {
                    var r = s.GetComponent<Renderer>();
                    if (r == null) continue;
                    var b = r.bounds;
                    area.AddPost(new Vector3(b.center.x, b.center.z, Mathf.Max(b.extents.x, b.extents.z) * 0.85f));
                    stones++;
                }

            Object.FindFirstObjectByType<PlayerInteractor>()?.Refresh();
            Debug.Log($"[AmberDays] 마당 채집 지점 {made}개, 돌 장애물 {stones}개");
        }

        static void Make(Transform parent, List<Transform> parts, string type, string label, int hands, float holdSize)
        {
            var rs = new List<Renderer>();
            foreach (var p in parts) rs.AddRange(p.GetComponentsInChildren<Renderer>(true));
            if (rs.Count == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);

            var node = new GameObject("Harvest_" + type);
            node.transform.SetParent(parent, true);
            node.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(node.transform, false);
            foreach (var p in parts) p.SetParent(visual, true);

            float radius = Mathf.Max(b.extents.x, b.extents.z) * 0.85f;
            var ip = node.AddComponent<InteractionPoint>();
            ip.targetName = "harvest";
            ip.reach = radius + 0.8f;
            ip.markerHeight = b.size.y + 0.3f;
            var h = node.AddComponent<HarvestNode>();
            h.itemType = type;
            h.displayName = label;
            h.hands = hands;
            h.holdSize = holdSize;
            h.radius = radius;
            h.visual = visual;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
