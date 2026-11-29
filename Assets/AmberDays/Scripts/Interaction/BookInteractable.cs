using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>diary.open 1.5초: 0.45 책을 가슴 앞으로, 0.8 표지 열림, 1.5 읽는 자세 + 다이어리 UI(DiaryPanel) 열림.</summary>
    [RequireComponent(typeof(InteractionPoint), typeof(BookProp))]
    public class BookInteractable : MonoBehaviour, IInteractable
    {
        public static BookInteractable Current { get; private set; }
        public BookProp Book { get; private set; }

        void Awake() => Book = GetComponent<BookProp>();

        public Prompt? GetPrompt(PlayerController p) =>
            p.Held != null || Book.inHand || p.IsLying ? (Prompt?)null : new Prompt("다이어리 펼치기");

        public void Act(PlayerController p)
        {
            bool seated = p.Seat != null;
            var home = transform.position;
            Current = this;
            var a = new PlayerAction(1.5f) { to = seated ? (Vector3?)null : p.StandPoint(home, 0.8f), face = home };
            a.At(0f, () => p.Play(seated ? PlayerAnimator.Action.Write_Desk : PlayerAnimator.Action.Open_Book));
            a.At(0.45f, () =>
            {
                Book.Body.SetParent(p.Socket(CharacterSockets.Socket.Carry), true);
                Book.inHand = true;
            });
            a.At(0.8f, () => Book.SetOpen(true));
            a.update = (t, dt) =>
            {
                if (!Book.inHand) return;
                Book.Body.localPosition = Vector3.Lerp(Book.Body.localPosition, new Vector3(0f, 0.02f, 0.04f), 0.2f);
                Book.Body.localRotation = Quaternion.Slerp(Book.Body.localRotation, Quaternion.Euler(-54f, 0f, 0f), 0.2f);
            };
            a.end = () =>
            {
                p.Reading = true;
                UI.DiaryPanel.Instance?.Open();
            };
            p.Run(a);
        }
    }
}
