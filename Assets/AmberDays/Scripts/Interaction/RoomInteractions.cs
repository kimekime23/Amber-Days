using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    public static class RoomInteractions
    {
        /// <summary>diary close 1.2초: 표지 닫힘 0~0.4, 0.6에 책 제자리로.</summary>
        public static void CloseBook(PlayerController p)
        {
            var bi = BookInteractable.Current;
            var a = new PlayerAction(1.2f);
            a.At(0f, () =>
            {
                if (p.Seat != null) p.Leave();
                else p.Play(PlayerAnimator.Action.Close_Book);
                bi?.Book.SetOpen(false, 0.4f);
            });
            a.At(0.6f, () =>
            {
                p.Reading = false;
                if (bi == null) return;
                bi.Book.inHand = false;
                PropBody.ReturnHome(bi.transform, bi.Book.Body, 0.35f);
            });
            p.Run(a);
        }

        /// <summary>easel close: 그림판이 열려 있으면 저장하며 닫고(스탬프 paint는 그렸을 때만), 아니면 자세만 풂.</summary>
        public static void StopPainting(PlayerController p)
        {
            if (UI.PaintPanel.IsOpen) UI.PaintPanel.Instance.Close(true);
            else p.Painting = false;
        }
    }
}
