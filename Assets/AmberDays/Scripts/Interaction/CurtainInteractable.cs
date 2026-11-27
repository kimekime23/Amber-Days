using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>curtain.toggle 1.4초: 0.45에 커튼 패널 X 스케일 0.32↔1(0.8초), 빛줄기 투명도 같이.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class CurtainInteractable : MonoBehaviour, IInteractable
    {
        Curtain curtain;
        PropAnchor stand;

        void Start()
        {
            curtain = FindFirstObjectByType<Curtain>();
            stand = InteractionUtil.Anchor(this, PropAnchor.Kind.CurtainStand);
        }

        public Prompt? GetPrompt(PlayerController p) =>
            p.Held != null || curtain == null ? (Prompt?)null : new Prompt(curtain.open ? "커튼 치기" : "커튼 걷기");

        public void Act(PlayerController p)
        {
            var sp = stand != null ? stand.transform.position : transform.position;
            var a = new PlayerAction(1.4f) { to = sp, face = new Vector3(sp.x, 0f, curtain.transform.position.z) };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Stretch));
            a.At(0.45f, () => curtain.Toggle());
            p.Run(a);
        }
    }
}
