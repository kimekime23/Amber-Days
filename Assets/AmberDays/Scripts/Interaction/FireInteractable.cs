using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>벽난로: fire.addLog / fire.ignite / fire.warm / fire.roast.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class FireInteractable : MonoBehaviour, IInteractable
    {
        FirePlace fire;
        PropAnchor stand;

        void Start()
        {
            fire = InteractionUtil.Or(GetComponentInParent<FirePlace>(), FindFirstObjectByType<FirePlace>);
            stand = InteractionUtil.Anchor(this, PropAnchor.Kind.FireStand);
        }

        Vector3 StandPos => stand != null ? stand.transform.position : transform.position;
        Vector3 TowardFire => (InteractionUtil.Flat(fire.Position) - InteractionUtil.Flat(StandPos)).normalized;

        public Prompt? GetPrompt(PlayerController p)
        {
            if (fire == null) return null;
            var h = p.Held;
            if (h != null && h.type == "log") return fire.fuel < 3f ? new Prompt("벽난로에 장작 넣기") : Prompt.Off("장작이 충분해요");
            if (h != null && h.IsFood)
            {
                if (h.cooked) return null;
                return fire.lit ? new Prompt($"벽난로에 {h.displayName} 굽기") : Prompt.Off("불을 피우거나 오븐을 써 보세요");
            }
            if (h != null) return null;
            if (!fire.lit && fire.fuel > 0f) return new Prompt("불 피우기");
            if (fire.lit) return new Prompt("불 쬐기");
            return Prompt.Off("장작 바구니에서 장작을 가져와요");
        }

        public void Act(PlayerController p)
        {
            var h = p.Held;
            var fp = fire.Position;
            if (h != null && h.type == "log") { AddLog(p, fp); return; }
            if (h != null && h.IsFood) { Roast(p, h, fp); return; }
            if (!fire.lit && fire.fuel > 0f) { Ignite(p, fp); return; }
            if (fire.lit) Warm(p, fp);
        }

        /// <summary>fire.addLog 1.3초: 서는 위치로, 0.58에 장작을 떼어 0.4초 포물선으로 화실에 → 연료+1, 연기.</summary>
        void AddLog(PlayerController p, Vector3 fp)
        {
            var a = new PlayerAction(1.3f) { to = StandPos, face = fp };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Put_Down));
            a.At(0.58f, () =>
            {
                var item = p.ReleaseHeld();
                if (item == null) return;
                var o = item.transform;
                var p0 = o.position;
                var s = fire.Slot;
                Tweens.Run(0.4f, k =>
                {
                    o.position = Vector3.Lerp(p0, s, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.3f;
                    o.Rotate(0f, 7f, 0f, Space.World);
                }, () =>
                {
                    Destroy(o.gameObject);
                    GameAudio.Play("sfx_wood_drop");
                    fire.AddLog();
                    for (int i = 0; i < 5; i++) Vfx.Smoke(fire.Position + new Vector3(-0.2f, 0.15f, 0f), new Color32(0xcb, 0xb5, 0x9e, 0xff), 0.15f, 0.8f, 0.5f, 0.2f, 0.3f);
                });
            });
            p.Run(a);
        }

        /// <summary>fire.ignite 2.6초: 웅크려 성냥 긋기, 0.7/0.95/1.2 불꽃, 1.45 점화·눈웃음·스탬프 fire.</summary>
        void Ignite(PlayerController p, Vector3 fp)
        {
            var sp = fp + new Vector3(-0.15f, 0.12f, 0f);
            var gold = new Color(1f, 0.816f, 0.439f);
            var a = new PlayerAction(2.6f) { to = StandPos, face = fp };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Kneel_Down));
            a.At(0.4f, () => p.Play(PlayerAnimator.Action.Light_Fire));
            a.At(0.6f, () => GameAudio.Play("sfx_match"));
            a.At(0.7f, () => Vfx.Spark(sp, gold));
            a.At(0.95f, () => Vfx.Spark(sp, gold));
            a.At(1.2f, () => Vfx.Spark(sp, gold, 6));
            a.At(1.45f, () =>
            {
                fire.Ignite();
                p.Happy(1.6f);
                SaveService.LogEvent("fire");
            });
            a.At(2.0f, () => p.Play(PlayerAnimator.Action.Kneel_Up));
            p.Run(a);
        }

        /// <summary>fire.warm 3.4초: 반쯤 웅크려 손 쬐기, 1.2에 눈웃음 2초.</summary>
        void Warm(PlayerController p, Vector3 fp)
        {
            var a = new PlayerAction(3.4f) { to = StandPos - TowardFire * 0.1f, face = fp };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Kneel_Down));
            a.At(1.2f, () => p.Happy(2f));
            a.At(2.7f, () => p.Play(PlayerAnimator.Action.Kneel_Up));
            p.Run(a);
        }

        /// <summary>fire.roast (roastSeconds+0.7): 0.4~roast 색 보간·연기·불티, roast+0.4 익음·김·스탬프 cook.</summary>
        void Roast(PlayerController p, HeldItem h, Vector3 fp)
        {
            float time = h.roastSeconds;
            var a = new PlayerAction(time + 0.7f) { to = StandPos + TowardFire * 0.15f, face = fp };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Kneel_Down));
            a.At(0.35f, () => p.Play(PlayerAnimator.Action.Roast_Food));
            a.update = (t, dt) =>
            {
                if (h == null || h.food == null) return;
                h.food.Rotate(0f, dt * 4f * Mathf.Rad2Deg, 0f, Space.Self);
                float pr = Mathf.Clamp01((t - 0.4f) / time);
                h.SetCookProgress(pr);
                var f = h.food.position;
                if (Random.value < dt * 5f * pr) Vfx.Smoke(f, new Color32(0xbf, 0xb0, 0xa2, 0xff), 0.1f, 1.2f, 0.4f, 0f, 0.5f);
                if (Random.value < dt * 2f) Vfx.Spark(f, new Color(1f, 0.816f, 0.439f), 1);
            };
            a.At(time + 0.3f, () => p.Leave());
            a.At(time + 0.4f, () =>
            {
                h.MarkCooked();
                SaveService.LogEvent("cook");
                p.Happy(1.4f);
                if (h.food != null)
                {
                    Vfx.Sparkle(h.food.position);
                    for (int i = 0; i < 4; i++) Vfx.Steam(h.food.position, 0.1f, 1.4f, 0.45f, 0.4f, 0.05f);
                }
            });
            a.At(time + 0.45f, () => p.Play(PlayerAnimator.Action.Kneel_Up));
            p.Run(a);
        }
    }
}
