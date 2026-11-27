using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>mug.drink 4.2초: 0.45 머그를 오른손에, 1.5/2.1/2.6 한 모금, 2.9 빈 컵·스탬프 drink, 3.05 김·하트, 3.6 제자리.</summary>
    [RequireComponent(typeof(InteractionPoint), typeof(Mug))]
    public class MugInteractable : MonoBehaviour, IInteractable
    {
        Mug mug;

        void Awake() => mug = GetComponent<Mug>();

        public Prompt? GetPrompt(PlayerController p)
        {
            if (p.Held != null || mug.inHand || p.IsLying) return null;
            return mug.full ? new Prompt(mug.DisplayName) : Prompt.Off("빈 컵이에요 · 주전자로 차를 끓여요");
        }

        public void Act(PlayerController p)
        {
            bool seated = p.Seat != null;
            var home = transform.position;
            var a = new PlayerAction(4.2f) { to = seated ? (Vector3?)null : p.StandPoint(home, 0.72f), face = home };
            a.At(0f, () => p.Play(seated ? PlayerAnimator.Action.Sit_Drink : PlayerAnimator.Action.Drink));
            a.At(0.45f, () =>
            {
                mug.Body.SetParent(p.Socket(CharacterSockets.Socket.RightHand), true);
                mug.inHand = true;
            });
            a.update = (t, dt) =>
            {
                if (!mug.inHand) return;
                mug.Body.localPosition = Vector3.Lerp(mug.Body.localPosition, Vector3.zero, 0.2f);
                // 손 소켓은 +Y가 손 앞, +Z가 위 → 머그의 위(+Y)를 소켓 +Z에 맞춤
                mug.Body.localRotation = Quaternion.Slerp(mug.Body.localRotation, Quaternion.Euler(90f, 0f, 0f), 0.2f);
            };
            a.At(2.9f, () =>
            {
                mug.SetFull(false);
                SaveService.LogEvent("drink");
            });
            a.At(3.05f, () =>
            {
                p.Happy(2f);
                var hp = p.HeadPosition;
                for (int i = 0; i < 4; i++) Vfx.Steam(hp, 0.09f, 1.5f, 0.5f, 0.35f, 0.04f);
                Vfx.Heart(hp + Vector3.up * 0.35f, 0.16f);
            });
            a.At(3.6f, () =>
            {
                mug.inHand = false;
                PropBody.ReturnHome(transform, mug.Body);
            });
            p.Run(a);
        }
    }
}
