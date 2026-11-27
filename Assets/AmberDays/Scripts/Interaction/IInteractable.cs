using AmberDays.Player;

namespace AmberDays.Interaction
{
    /// <summary>안내 문구. disabled면 회색으로 보이고 실행되지 않음(interactions.json disabledPrompt).</summary>
    public readonly struct Prompt
    {
        public readonly string text;
        public readonly bool disabled;

        public Prompt(string text, bool disabled = false)
        {
            this.text = text;
            this.disabled = disabled;
        }

        public static Prompt? None => null;
        public static Prompt Off(string text) => new Prompt(text, true);
    }

    /// <summary>상호작용 대상. 같은 오브젝트의 InteractionPoint가 위치·도달 범위를 가짐.</summary>
    public interface IInteractable
    {
        /// <summary>지금 보여 줄 안내. null이면 대상에서 빠짐.</summary>
        Prompt? GetPrompt(PlayerController p);
        void Act(PlayerController p);
    }
}
