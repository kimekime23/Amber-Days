using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>jar.treat 1.1초: 0~0.9 뚜껑 들썩(FBX는 통이 통통), 0.5에 생선 간식을 오른손에.</summary>
    [RequireComponent(typeof(InteractionPoint), typeof(JarProp))]
    public class JarInteractable : MonoBehaviour, IInteractable
    {
        JarProp jar;

        void Awake()
        {
            jar = GetComponent<JarProp>();
            if (jar == null) jar = gameObject.AddComponent<JarProp>();
        }

        public Prompt? GetPrompt(PlayerController p) => p.Held != null ? (Prompt?)null : new Prompt("고양이 간식 꺼내기");

        public void Act(PlayerController p)
        {
            jar.Rattle();
            var a = new PlayerAction(1.1f) { face = transform.position };
            a.At(0f, () => p.Play(PlayerAnimator.Action.Pick_Up));
            a.At(0.5f, () =>
            {
                p.Give("treat");
                Vfx.Sparkle(transform.position + Vector3.up * 0.4f);
            });
            p.Run(a);
        }
    }
}
