using System.Collections.Generic;
using AmberDays.Player;
using AmberDays.UI;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 상호작용 대상 고르기(interactions.json targetSelection) + E/Space/Enter 실행 + Q 내려놓기.
    /// - 점수 = 거리 - dot(정면, 대상 방향)*0.6 + (disabled ? 0.8 : 0)
    /// - 앉아 있으면 reachWhileSeated 대상과 자기 좌석만, 침대에 누우면 침대(일어나기)만
    /// - 익은 음식을 들고 있으면 '먹기'가 우선(침대 제외)
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteractor : MonoBehaviour
    {
        PlayerController player;
        readonly List<(InteractionPoint point, IInteractable target)> targets = new List<(InteractionPoint, IInteractable)>();

        public InteractionPoint CurrentPoint { get; private set; }
        public Prompt? CurrentPrompt { get; private set; }
        System.Action currentAct;

        void Start()
        {
            player = GetComponent<PlayerController>();
            Refresh();
        }

        /// <summary>대상 목록 다시 모으기(가구 FBX 교체·고양이 생성 뒤).</summary>
        public void Refresh()
        {
            targets.Clear();
            foreach (var ip in FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None))
                if (ip.TryGetComponent<IInteractable>(out var t)) targets.Add((ip, t));
        }

        void Update()
        {
            Select();
            var kb = Keyboard.current;
            if (kb == null || PlayerController.InputBlocked) return;
            if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Interact();
            if (kb.qKey.wasPressedThisFrame) player.Drop();
            if (kb.escapeKey.wasPressedThisFrame && (player.Reading || player.Painting)) Interact();
        }

        public void Interact()
        {
            if (player.Busy || CurrentPrompt == null || CurrentPrompt.Value.disabled) return;
            currentAct?.Invoke();
        }

        void Select()
        {
            CurrentPoint = null;
            CurrentPrompt = null;
            currentAct = null;
            if (PlayerController.InputBlocked || player.Busy)
            {
                HudView.SetPrompt(null, player.Held != null && !player.Busy, null);
                return;
            }

            // 다이어리 읽기·그림 그리기 중에는 닫기만(창이 열려 있으면 입력이 막혀 여기 오지 않음 → 창을 닫은 뒤의 예비 경로)
            if (player.Reading || player.Painting)
            {
                var close = player.Reading ? "다이어리 덮기" : "그림 그만 그리기";
                CurrentPrompt = new Prompt(close);
                currentAct = player.Reading ? (System.Action)(() => RoomInteractions.CloseBook(player)) : () => RoomInteractions.StopPainting(player);
                HudView.SetPrompt(CurrentPrompt, false, null);
                return;
            }

            var held = player.Held;
            if (held != null && held.IsFood && held.cooked && !player.IsLying)
            {
                CurrentPrompt = new Prompt($"{held.displayName} 먹기");
                currentAct = () => HeldActions.Eat(player);
            }
            else
            {
                Find();
                if (CurrentPrompt == null && held != null) HeldPrompt(held);
            }

            bool showMarker = CurrentPoint != null && CurrentPrompt != null && !CurrentPrompt.Value.disabled &&
                              !(player.Seat != null && CurrentPoint == player.Seat.interactPoint?.GetComponent<InteractionPoint>());
            HudView.SetPrompt(CurrentPrompt, held != null, showMarker ? CurrentPoint : null);
        }

        void Find()
        {
            float best = float.MaxValue;
            var p = player.Position;
            var fwd = player.Forward;
            var seat = player.Seat;
            InteractionPoint ownSeatPoint = seat != null && seat.interactPoint != null ? seat.interactPoint.GetComponent<InteractionPoint>() : null;
            foreach (var (ip, target) in targets)
            {
                if (ip == null || !ip.isActiveAndEnabled) continue;
                if (seat != null)
                {
                    if (!ip.reachWhileSeated) continue;
                    if (ip.seat != null && ip != ownSeatPoint) continue;
                    if (seat.type == Seat.SeatType.Bed && ip != ownSeatPoint) continue;
                }
                var d3 = ip.transform.position - p;
                d3.y = 0f;
                float d = d3.magnitude;
                float r = seat != null ? (ip.seatedReachRadius > 0f ? ip.seatedReachRadius : 1.7f) : ip.reach;
                if (d > r && !(seat != null && ip == ownSeatPoint)) continue;
                var pr = target.GetPrompt(player);
                if (pr == null) continue;
                float score = d - (d > 1e-4f ? Vector3.Dot(fwd, d3 / d) : 0f) * 0.6f + (pr.Value.disabled ? 0.8f : 0f);
                if (score < best)
                {
                    best = score;
                    CurrentPoint = ip;
                    CurrentPrompt = pr;
                    var t = target;
                    currentAct = () => t.Act(player);
                }
            }
        }

        void HeldPrompt(HeldItem h)
        {
            if (h.IsRawFood) CurrentPrompt = Prompt.Off("벽난로나 오븐에서 구울 수 있어요");
            else if (h.type == "log") CurrentPrompt = Prompt.Off("벽난로로 가져가 보세요");
            else if (h.type == "treat") CurrentPrompt = Prompt.Off("고양이에게 가져가 보세요");
        }
    }

    /// <summary>손에 든 것으로 하는 행동(먹기).</summary>
    public static class HeldActions
    {
        /// <summary>food.eat: 3.0초. 0.9/1.5/2.1 한 입(크기 ×0.66, 부스러기), 2.4 사라짐·반짝임·하트·스탬프 eat.</summary>
        public static void Eat(PlayerController p)
        {
            var h = p.Held;
            if (h == null) return;
            if (h.stick != null && h.food != null)
            {
                h.food.SetParent(h.transform, true);
                h.stick.gameObject.SetActive(false);
            }
            void Bite()
            {
                if (h == null || h.food == null) return;
                h.food.localScale *= 0.66f;
                for (int i = 0; i < 4; i++)
                    Vfx.Emit(Vfx.Kind.Smoke, h.food.position, h.cookedColor, 0.04f, 0.6f,
                        new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.3f, 0.8f), Random.Range(-0.3f, 0.3f)), 0f, 0.3f);
            }
            var a = new PlayerAction(3.0f);
            a.At(0f, () => p.Play(p.Seat != null ? PlayerAnimator.Action.Sit_Eat : PlayerAnimator.Action.Eat_Food));
            a.At(0.9f, Bite).At(1.5f, Bite).At(2.1f, Bite);
            a.At(2.4f, () =>
            {
                p.ClearHeld();
                p.Happy(1.8f);
                SaveService.LogEvent("eat");
                Vfx.Sparkle(p.HeadPosition);
                Vfx.Heart(p.HeadPosition + Vector3.up * 0.35f, 0.15f);
            });
            a.update = (t, dt) =>
            {
                if (h != null && h.food != null) h.food.localPosition = Vector3.Lerp(h.food.localPosition, new Vector3(0f, 0.08f, 0.04f), 0.15f);
            };
            p.Run(a);
        }
    }
}
