using AmberDays.Player;
using AmberDays.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmberDays.World
{
    /// <summary>
    /// 씬 이동(오두막 ↔ 호숫가): 입력 막기 → 화면 페이드아웃 → 씬 로드 → 도착 지점(SceneEntry)에 플레이어 배치 → 페이드인.
    /// </summary>
    public static class SceneTravel
    {
        public const string CottageScene = "Cottage";
        public const string LakeScene = "Lake";

        /// <summary>도착할 SceneEntry의 id. 없으면 씬 기본 위치.</summary>
        public static string PendingEntry { get; private set; }
        public static bool Traveling { get; private set; }
        static bool arrivalFade;

        public static void Go(string scene, string entryId)
        {
            if (Traveling) return;
            Traveling = true;
            PendingEntry = entryId;
            PlayerController.InputBlocked = true;
            HudView.SetPrompt(null, false, null);
            HudView.Fade(() =>
            {
                arrivalFade = true;
                SceneManager.LoadScene(scene);
            });
        }

        /// <summary>HudView가 켜질 때 한 번: 도착 페이드인을 할지.</summary>
        public static bool ConsumeArrivalFade()
        {
            bool f = arrivalFade;
            arrivalFade = false;
            return f;
        }

        /// <summary>SceneEntry가 도착을 처리한 뒤 부름.</summary>
        internal static void Arrived()
        {
            PendingEntry = null;
            Traveling = false;
            PlayerController.InputBlocked = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PendingEntry = null;
            Traveling = false;
            arrivalFade = false;
            CollisionWorld.Area = null;
        }
    }
}
