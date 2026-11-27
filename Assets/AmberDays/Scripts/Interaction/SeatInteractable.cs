using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>seat.sit: "좌석 name" 0.65초(침대 0.9)로 좌석에 앉거나 눕기, 다시 누르면 일어나기.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class SeatInteractable : MonoBehaviour, IInteractable
    {
        Seat seat;

        void Awake() => seat = GetComponent<InteractionPoint>().seat;

        public Prompt? GetPrompt(PlayerController p)
        {
            if (seat == null) return null;
            if (p.Seat == seat) return new Prompt("일어나기");
            bool bed = seat.type == Seat.SeatType.Bed;
            if (p.Seat == null && (p.Held == null || (p.Held.hands == 1 && !bed))) return new Prompt(seat.displayName);
            return null;
        }

        public void Act(PlayerController p)
        {
            if (p.Seat == seat) p.StandUp();
            else p.Sit(seat);
        }
    }
}
