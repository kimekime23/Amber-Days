using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>easel.paint 0.8초: 이젤 앞 0.85m로 가서 붓질 자세 + 그림판 UI(PaintPanel) 열림.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class EaselInteractable : MonoBehaviour, IInteractable
    {
        public Prompt? GetPrompt(PlayerController p) => p.Held != null ? (Prompt?)null : new Prompt("이젤에서 그림 그리기");

        public void Act(PlayerController p)
        {
            var easel = GetComponentInParent<FurnitureInstance>();
            var basePos = easel != null ? easel.transform.position : transform.position;
            var fwd = easel != null ? easel.transform.forward : Vector3.forward;
            var a = new PlayerAction(0.8f) { to = basePos + fwd * 0.85f, toDuration = 0.6f, face = basePos };
            a.end = () =>
            {
                p.Painting = true;
                UI.PaintPanel.Instance?.Open();
            };
            p.Run(a);
        }
    }
}
