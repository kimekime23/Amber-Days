using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>kettle.brew 4.2초: 손잡이 돌리기, 파란 불꽃, 덜컹·김, 3.05 휘슬, 3.4 빈 머그 모두 채움·스탬프 kettle.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class KettleInteractable : MonoBehaviour, IInteractable
    {
        Kettle kettle;
        PropAnchor stand;
        Mug[] mugs;

        void Start()
        {
            kettle = FindFirstObjectByType<Kettle>();
            stand = InteractionUtil.Anchor(this, PropAnchor.Kind.KettleStand);
            mugs = FindObjectsByType<Mug>(FindObjectsSortMode.None);
        }

        public Prompt? GetPrompt(PlayerController p)
        {
            if (p.Held != null || kettle == null) return null;
            return mugs.Any(m => !m.full) ? new Prompt("주전자로 차 끓이기") : Prompt.Off("차가 아직 따뜻해요");
        }

        public void Act(PlayerController p)
        {
            var a = new PlayerAction(4.2f) { to = stand != null ? stand.transform.position : transform.position, face = kettle.transform.position };
            a.At(0.2f, () => p.Play(PlayerAnimator.Action.Pour_Drink));
            a.update = (t, dt) =>
            {
                bool on = t > 0.6f && t < 3.6f;
                float boil = Mathf.Clamp01((t - 1f) / 2f) * (t < 3.6f ? 1f : 0f);
                kettle.Tick(t, on, boil);
            };
            a.At(3.05f, () =>
            {
                for (int i = 0; i < 10; i++) Vfx.Steam(kettle.SpoutPosition, 0.12f, 1.8f, 0.6f, Random.Range(0.8f, 1.4f), 0.05f);
                p.Happy(1.8f);
            });
            a.At(3.4f, () =>
            {
                SaveService.LogEvent("kettle");
                foreach (var m in mugs)
                    if (!m.full)
                    {
                        m.SetFull(true);
                        Vfx.Sparkle(m.Body.position + Vector3.up * 0.15f);
                    }
            });
            a.end = () => kettle.Settle();
            p.Run(a);
        }
    }
}
