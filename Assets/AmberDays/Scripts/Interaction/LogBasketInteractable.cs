using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>logs.pickup: 빈손 → "장작 꺼내기" 0.95초, 0.42에 장작(양손)을 가슴 앞에, 바구니 bump.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class LogBasketInteractable : MonoBehaviour, IInteractable
    {
        public Prompt? GetPrompt(PlayerController p) => p.Held != null ? (Prompt?)null : new Prompt("장작 꺼내기");

        public void Act(PlayerController p)
        {
            var basket = GetComponentInParent<FurnitureInstance>();
            var a = new PlayerAction(0.95f) { face = transform.position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pick_Up));
            a.At(0.42f, () =>
            {
                p.Give("log");
                if (basket != null) Tweens.Bump(basket.visualRoot);
            });
            p.Run(a);
        }
    }
}
