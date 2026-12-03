using System.Linq;
using AmberDays.Interaction;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Cat
{
    /// <summary>cat.feed / cat.pet.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class CatInteractable : MonoBehaviour, IInteractable
    {
        public CatBrain cat;

        public Prompt? GetPrompt(PlayerController p)
        {
            if (cat == null || cat.state == CatBrain.State.Eat || cat.state == CatBrain.State.Jump || p.IsLying) return null; // 의자면 일어나서 함(PlayerInteractor)
            if (p.Held != null && p.Held.type == "treat") return cat.Elevation > 0.1f ? (Prompt?)null : new Prompt("고양이에게 간식 주기");
            if (p.Held == null) return new Prompt(cat.state == CatBrain.State.Sleep ? "자는 고양이 쓰다듬기" : "고양이 쓰다듬기");
            return null;
        }

        public void Act(PlayerController p)
        {
            var sp = p.StandPoint(cat.Position, 0.7f);
            if (p.Held != null && p.Held.type == "treat") { Feed(p, sp); return; }
            Pet(p, sp);
        }

        /// <summary>고양이 모델 배율(프리팹 루트 스케일, CatCharacterBuilder.WorldScale). 없으면 1.</summary>
        float CatScale
        {
            get
            {
                var a = cat != null ? cat.GetComponentInChildren<Animator>() : null;
                return a != null ? a.transform.lossyScale.y : 1f;
            }
        }

        /// <summary>cat.feed 2.6초: 웅크림, 1.05에 간식을 고양이 앞(작업 크기 0.34 × 고양이 배율)에 놓음 → eat 3.2초, 스탬프 treat.
        /// 0.34 = 리깅 모델 Cat_Eat에서 코가 닿는 거리(작업 크기). 프로토타입 값은 0.32였음.</summary>
        void Feed(PlayerController p, Vector3 sp)
        {
            cat.Attend(4f);
            var a = new PlayerAction(2.6f) { to = sp, face = cat.Position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Feed_Cat));
            a.At(1.05f, () =>
            {
                var item = p.ReleaseHeld();
                if (item == null) return;
                var o = item.transform;
                var dst = cat.Position + cat.Forward * (0.34f * CatScale);
                dst.y = 0.03f;
                var p0 = o.position;
                Tweens.Run(0.35f, k => o.position = Vector3.Lerp(p0, dst, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.1f, () =>
                {
                    GameAudio.Play("sfx_cat");
                    cat.StartEating(o.gameObject);
                    SaveService.LogEvent("treat");
                });
            });
            a.At(1.8f, () => p.Happy(1.5f));
            p.Run(a);
        }

        /// <summary>cat.pet 3.4초: 0.55 petted 3.5초·스탬프 pet, 0.9/1.7/2.5 하트.</summary>
        void Pet(PlayerController p, Vector3 sp)
        {
            if (cat.state != CatBrain.State.Sleep) cat.Attend(4f);
            var a = new PlayerAction(3.4f) { to = sp, face = cat.Position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pet_Cat));
            a.At(0.55f, () =>
            {
                GameAudio.Play("sfx_cat_purr", 0.8f, 0f);
                cat.Set(CatBrain.State.Petted, 3.5f);
                SaveService.LogEvent("pet");
            });
            a.At(0.9f, () =>
            {
                Vfx.Heart(cat.Position + Vector3.up * 0.6f);
                p.Happy(2.6f);
            });
            a.At(1.7f, () => Vfx.Heart(cat.Position + new Vector3(0.1f, 0.65f, 0f), 0.17f));
            a.At(2.5f, () => Vfx.Heart(cat.Position + new Vector3(-0.1f, 0.6f, 0f), 0.22f));
            p.Run(a);
        }
    }
}
