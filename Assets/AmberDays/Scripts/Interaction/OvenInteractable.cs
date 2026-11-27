using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>oven.bake: bake = roastSeconds+1.5, 전체 bake+3.2초. 문 열고 꼬치 넣고 닫고, 주황빛에 굽고, 다시 꺼냄.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class OvenInteractable : MonoBehaviour, IInteractable
    {
        Oven oven;
        PropAnchor stand;

        void Start()
        {
            oven = InteractionUtil.Or(GetComponentInParent<Oven>(), FindFirstObjectByType<Oven>);
            stand = InteractionUtil.Anchor(this, PropAnchor.Kind.OvenFrontStand);
        }

        public Prompt? GetPrompt(PlayerController p)
        {
            var h = p.Held;
            return h != null && h.IsRawFood && oven != null ? new Prompt($"오븐에 {h.displayName} 굽기") : (Prompt?)null;
        }

        public void Act(PlayerController p)
        {
            var h = p.Held;
            float bake = h.roastSeconds + 1.5f;
            bool inOven = false;
            var cav = oven.Cavity;
            var a = new PlayerAction(bake + 3.2f) { to = stand != null ? stand.transform.position : transform.position, face = cav };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Kneel_Down));
            a.update = (t, dt) =>
            {
                float open = Anim.Env(t, 0.3f, 0.6f, 1.2f, 1.5f) + Anim.Env(t, bake + 1.2f, bake + 1.5f, bake + 2.4f, bake + 2.7f);
                oven.SetOpen(open);
                bool baking = t > 1.5f && t < bake + 1.3f;
                oven.Tick(baking);
                if (inOven && baking)
                {
                    h.SetCookProgress(Mathf.Clamp01((t - 1.5f) / (bake - 0.2f)));
                    if (Random.value < dt * 2f) Vfx.Smoke(oven.transform.position + new Vector3(0f, 0.95f, -0.3f), new Color32(0xd8, 0xcc, 0xc0, 0xff), 0.15f, 1.6f, 0.35f, 0f, 0.4f);
                }
            };
            a.At(0.9f, () =>
            {
                var o = h.transform;
                o.SetParent(null, true);
                inOven = true;
                var p0 = o.position;
                var q0 = o.rotation;
                var tq = Quaternion.LookRotation(Vector3.up, -oven.transform.forward);
                Tweens.Run(0.35f, k =>
                {
                    o.position = Vector3.Lerp(p0, cav, k);
                    o.rotation = Quaternion.Slerp(q0, tq, k);
                });
            });
            a.At(bake + 2.0f, () =>
            {
                var o = h.transform;
                o.SetParent(p.Socket(CharacterSockets.Socket.RightHand), true);
                var p0 = o.localPosition;
                var q0 = o.localRotation;
                Tweens.Run(0.35f, k =>
                {
                    o.localPosition = Vector3.Lerp(p0, Vector3.zero, k);
                    o.localRotation = Quaternion.Slerp(q0, Quaternion.identity, k);
                });
            });
            a.At(bake + 2.3f, () =>
            {
                inOven = false;
                h.MarkCooked();
                SaveService.LogEvent("cook");
                p.Happy(1.6f);
                if (h.food != null)
                {
                    Vfx.Sparkle(h.food.position);
                    for (int i = 0; i < 5; i++) Vfx.Steam(h.food.position, 0.1f, 1.4f, 0.5f, 0.45f, 0.05f);
                }
            });
            a.At(bake + 2.7f, () => p.Play(PlayerAnimator.Action.Kneel_Up));
            p.Run(a);
        }
    }
}
