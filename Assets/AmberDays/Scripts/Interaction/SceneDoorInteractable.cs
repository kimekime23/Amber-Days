using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 다른 씬으로 가는 출입 지점(오두막 → 호숫가 오솔길, 호숫가 → 오두막). E → 페이드 → 씬 로드 → targetEntry 위치에 도착.
    /// </summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class SceneDoorInteractable : MonoBehaviour, IInteractable
    {
        public string label = "호숫가로 가기";
        public string targetScene = SceneTravel.LakeScene;
        public string targetEntry = "from_cottage";

        public Prompt? GetPrompt(PlayerController p)
        {
            if (SceneTravel.Traveling) return null;
            if (p.Held != null) return Prompt.Off("손에 든 것을 내려놓고(Q) 가요");
            return new Prompt(label);
        }

        public void Act(PlayerController p)
        {
            if (p.Held != null || SceneTravel.Traveling) return;
            // 문 쪽을 바라보며 한두 걸음 → 페이드
            var to = transform.position;
            to.y = 0f;
            var a = new PlayerAction(0.5f) { face = to };
            a.At(0.15f, () => SceneTravel.Go(targetScene, targetEntry));
            p.Run(a);
        }
    }
}
