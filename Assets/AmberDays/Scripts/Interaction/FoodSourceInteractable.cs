using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>food.pickup: 빈손 → "{음식} 꺼내기" 0.95초, 0.42에 꼬치 음식을 오른손에.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class FoodSourceInteractable : MonoBehaviour, IInteractable
    {
        PropAnchor source;
        string type;

        void Start()
        {
            type = GetComponent<InteractionPoint>().targetName;
            source = InteractionUtil.Anchor(this, PropAnchor.Kind.FoodSource, type);
        }

        public Prompt? GetPrompt(PlayerController p)
        {
            if (p.Held != null) return null;
            return new Prompt($"{p.ItemDef(type)?.name ?? type} 꺼내기");
        }

        public void Act(PlayerController p)
        {
            var target = source != null ? source.transform.position : transform.position;
            var a = new PlayerAction(0.95f) { face = target };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pick_Up));
            a.At(0.42f, () =>
            {
                p.Give(type);
                if (source != null) Tweens.Bump(PropBody.Ensure(source.transform));
            });
            p.Run(a);
        }
    }
}
