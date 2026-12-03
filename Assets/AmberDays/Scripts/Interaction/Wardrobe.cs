using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 옷장(방의 트렁크): 평상복 ↔ 잠옷 갈아입기. 트렁크 앞에서 뚜껑 쪽으로 손을 넣었다가(Pick_Up) 몽글한 연기 속에 옷이 바뀜.
    /// 고른 옷은 CharacterOutfit이 저장. 트렁크가 없으면 만들지 않음. PlayerController.Start에서 Setup.
    /// </summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class Wardrobe : MonoBehaviour, IInteractable
    {
        FurnitureInstance trunk;

        public Prompt? GetPrompt(PlayerController p)
        {
            var o = p.Outfit;
            if (o == null || p.Held != null || p.Seat != null) return null;
            return new Prompt(o.Current == CharacterOutfit.Outfit.Pajama ? "평상복으로 갈아입기" : "잠옷으로 갈아입기");
        }

        public void Act(PlayerController p)
        {
            var o = p.Outfit;
            if (o == null) return;
            var next = o.Current == CharacterOutfit.Outfit.Pajama ? CharacterOutfit.Outfit.Everyday : CharacterOutfit.Outfit.Pajama;
            var c = trunk != null ? trunk.transform.position : transform.position;
            var a = new PlayerAction(1.7f) { to = p.StandPoint(c, 0.75f), face = c };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pick_Up));
            a.At(0.55f, () =>
            {
                GameAudio.Play("sfx_cloth");
                var at = p.Position + Vector3.up * (0.45f * p.characterHeight);
                for (int i = 0; i < 9; i++)
                    Vfx.Smoke(at + Random.insideUnitSphere * 0.18f * p.characterHeight, new Color32(0xf6, 0xea, 0xd8, 0xff), 0.22f, 0.9f, 0.75f, 0.25f, 0.25f);
            });
            a.At(0.7f, () =>
            {
                o.Wear(next);
                Vfx.Sparkle(p.HeadPosition);
            });
            a.At(1.1f, () => p.Happy(1.4f));
            p.Run(a);
        }

        public static void Setup()
        {
            if (FindFirstObjectByType<Wardrobe>() != null) return;
            var t = FurnitureRegistry.All.FirstOrDefault(f => f != null && f.id == "trunk");
            if (t == null) return;
            var go = new GameObject("Wardrobe");
            go.transform.SetParent(t.transform, false);
            go.transform.localPosition = Vector3.up * 0.5f;
            var w = go.AddComponent<Wardrobe>();
            w.trunk = t;
            var ip = go.AddComponent<InteractionPoint>();
            ip.targetName = "wardrobe";
            ip.reach = 1.3f;
            ip.markerHeight = 0.5f;
            FindFirstObjectByType<PlayerInteractor>()?.Refresh();
        }
    }
}
