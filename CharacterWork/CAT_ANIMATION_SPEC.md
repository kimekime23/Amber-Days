# 고양이 모델 · 리깅 · 애니메이션 요청서

Unity에서 고양이 행동(`CatBrain`)은 이미 동작해요. 모델이 오면 프리팹을 아래 위치에 두고
메뉴 **Amber Days → Build Room From Layout**을 한 번 실행하면 임시 고양이 대신 들어가요.

- 프리팹 위치: `Assets/AmberDays/Prefabs/Characters/Cat.prefab` (루트 아래에 Animator)
- 위치 이동·회전·점프 궤적은 스크립트가 해요. **클립은 제자리(in-place), Root Motion 끔.**

## 1. 모델 · 리그

| 항목 | 기준 |
|---|---|
| 정면 | Blender +Y = Unity +Z (캐릭터와 같은 FBX 설정: Forward -Z, Up Y, Apply Transform) |
| 원점 | 네 발 사이 바닥 |
| 크기 | 프로토타입 고양이는 머리 꼭대기 약 0.44m(캐릭터 1.48m 기준). AmberGirl이 1m라 비율대로면 **약 0.30m**. 확정 필요 |
| 본 | 머리 1, **꼬리 6마디**(HANDOFF), 네 다리, 척추 2~3 |
| 눈 | 깜빡임·눈 감기용 블렌드셰이프 또는 눈꺼풀 본(잠·쓰다듬기·그루밍 때 감음) |
| 색 | 진저(#EB9A50), 짙은 줄무늬(#C9733A), 배·발·꼬리 끝 크림(#FDEEDB), 올리브 목줄 + 황동 방울 |

## 2. 클립 목록

| 클립 이름 | 루프 | 길이 | 쓰는 상태 | 내용 |
|---|---|---|---|---|
| `Cat_Stand_Idle` | O | 2~3초 | 걷다 멈춤 | 네 발로 서서 숨쉬기, 꼬리 살랑 |
| `Cat_Walk` | O | 1주기 | wander, toSleep | **0.8m/s**에서 발이 미끄러지지 않게 |
| `Cat_Trot` | O | 1주기 | follow | **1.6m/s**, 꼬리를 세움 |
| `Cat_Sit` | X | 0.4초 | 앉기 시작 | 선 자세 → 앉은 자세 |
| `Cat_Sit_Idle` | O | 3~4초 | idle, attend | 앉아서 꼬리 감고 살랑, 가끔 깜빡임 |
| `Cat_Sit_Beg` | O | 1~2초 | follow(1m 앞 도착) | 앉아서 올려다보며 **꼬리를 크게 흔듦** |
| `Cat_Groom` | O | 1~1.5초 | groom(3~5초) | 앉아서 앞발 하나 들고 핥기(약 1초에 1번), 눈 반쯤 감음 |
| `Cat_Sleep_Enter` | X | 0.8초 | 잠들기 | 몸을 둥글게 말고 꼬리로 감쌈 |
| `Cat_Sleep_Loop` | O | 약 4초 | sleep(16~28초) | 둥글게 누워 느린 숨, 눈 감음 |
| `Cat_Sleep_Exit` | X | 1초 | 깨기 | 고개 들고 기지개 |
| `Cat_Petted` | O | 약 2.6초 | petted(3.5초) | 앉아서 눈 감고 고개를 좌우로 기울임, 골골(미세 진동) |
| `Cat_Eat` | O | 0.7초 | eat(3.2초) | 고개를 바닥(앞 0.32m 간식)까지 숙이고 씹기 |
| `Cat_Jump_Up` | X | **0.55초** | 높은 잠자리 오르기 | 웅크림 → 도약 → 착지. 궤적 최고점 +0.42m, 최대 0.7m 높이 차 |
| `Cat_Jump_Down` | X | **0.55초** | 내려오기 | 앞발부터 착지 |

- 쳐다보기: 머리를 좌우 ±52°까지 돌려 플레이어를 봐요. 클립이 없으면 스크립트가 머리 본을 직접 돌려요.
  클립으로 만들려면 `Cat_Look_L` / `Cat_Look_R`(머리만, 1프레임 포즈)을 추가로 주세요.
- 잠자리 높이: 러그 2곳 0m, 고양이 바구니 0.2m, 창가 0.63m, 침대 0.7m.

## 3. Animator 파라미터 (스크립트가 매 프레임 넣는 값)

| 이름 | 종류 | 값 |
|---|---|---|
| `MoveSpeed` | Float | 현재 이동 속도 m/s (0, 0.8 걷기, 1.6 따라오기). 블렌드 트리: 0 Stand_Idle → 0.8 Walk → 1.6 Trot |
| `Pose` | Int | 0 Walk(이동·서 있음), 1 Sit, 2 Groom, 3 Sleep, 4 Petted, 5 Eat, 6 Jump |
| `HeadYaw` | Float | -1~1 (= ±52°). 없으면 머리 본을 직접 돌림 |
| `Jump` | Trigger | 점프 시작 순간 |
| `JumpUp` | Bool | true 올라감 / false 내려옴 (`Jump`보다 먼저 설정됨) |
| `Elevated` | Bool | 높은 곳(0.1m 이상)에 있음 |

- follow 중 1m 앞에 도착하면 `Pose = 1`(Sit)이에요. 그때 `Cat_Sit_Beg`을 쓰려면 Animator에서
  `MoveSpeed`가 0이 되기 직전 1.6이었는지 구분하기 어려우니, 원하시면 `Begging` Bool을 추가할게요.
- Animation Event는 필요 없어요(소리를 넣을 때 착지·골골 이벤트를 추가하면 돼요).

## 4. 상태 규칙 요약 (interactions.json `cat`)

- wander: 랜덤 지점(30%는 플레이어 근처)으로 걷고, 도착하면 idle 40% / groom 22% / 잠자리 23% / 다시 산책 15%. 밤에는 잠자리 쪽 확률이 올라감
- toSleep: 잠자리 앞까지 걷고, 높은 곳이면 0.55초 점프
- 잠자리 가중치: 불이 켜져 있으면 러그 2곳이 3배
- follow: 플레이어가 간식을 들면 8m 안(자는 중이면 3.5m)에서 따라와 1m 앞에 앉음
- 1.2초 동안 거의 못 움직이면 목표를 다시 고름
