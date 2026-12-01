# Amber Days — 플레이어 캐릭터(AmberGirl) 작업·검수 보고서

작성일 2026-11-27 · Blender 5.2 (CLI) · Unity 6000.3.25f1 / URP 17.3 · 캐릭터 키 1.00 m

모든 단계는 `CharacterWork/scripts/`의 파이썬 스크립트로 재현 가능하게 만들었다. 각 단계마다 Blender 렌더(Workbench, 텍스처 표시)와 변형된 메시/본 위치의 수치 검사로 확인했고, 마지막으로 Unity 배치 모드에서 실제 임포트·Avatar 생성·컨트롤러 빌드를 돌려 검증했다.

---

## 1. 산출물

| 요구 산출물 | 위치 |
|---|---|
| 원본 FBX (수정 안 함) | `CharacterWork/00_original/cute_girl_3d_model.fbx` (+ `.fbm` 텍스처) |
| 리터칭된 Blender 원본 | `CharacterWork/export/Blender/AmberGirl_01_Retouched.blend` |
| 리깅+애니메이션 Blender | `CharacterWork/export/Blender/AmberGirl_02_Rigged_Animated.blend` (액션 38개, IK/FK 컨트롤 포함, 텍스처 패킹) |
| Unity용 캐릭터 FBX | `Assets/AmberDays/Art/Characters/AmberGirl/AmberGirl.fbx` |
| 개별 애니메이션 FBX | `Assets/AmberDays/Art/Characters/AmberGirl/Animations/AmberGirl@<클립>.fbx` × 38 |
| PNG 텍스처 | `.../AmberGirl/Textures/T_AmberGirl_BaseColor.png` (2048², 원본 JPG에서 무손실 변환) |
| Animator Controller | `.../AmberGirl/AmberGirl.controller` (에디터 메뉴로 생성, 아래 7장) |
| 프리팹 | `Assets/AmberDays/Prefabs/Characters/AmberGirl_Player.prefab` (메뉴로 생성) |
| 애니메이션 검수 영상 | `CharacterWork/export/ReviewVideos/AmberGirl_AnimationReview.mp4` (전체 4,121프레임) + 클립별 MP4 38개 |
| 검수 이미지 | `CharacterWork/renders/clip_<클립>.png` (정면 3/4 + 측면, 6프레임씩) 외 |
| 수치 검수 결과 | `CharacterWork/renders/validation.json`, Unity 리포트 `unity_report.json` |
| 클립 메타데이터 | `.../AmberGirl/AmberGirl_animations.json` (루프·이벤트·커브·소품 시점) |

---

## 2. 모델 검수 및 리터칭

### 원본 분석 (`01_inspect.py`, `03_islands.py`, `04_sections.py`)
- Tripo 생성 단일 메시 1개, 머티리얼 1개, 정점 5,639 / 면 6,491 (삼각형 2,451 + 사각형 4,040), UV 1세트, 2048² 베이스컬러 1장.
- 연결 덩어리(아일랜드) 38개로 부위가 나뉘어 있음:
  머리+머리카락+얼굴(1,962) · 몸통+코트+소매+치마(1,295) · 다리/신발 좌우(241씩) · 손 좌우(123씩) · 안경 · 머리 리본·하트핀·진주핀·밀이삭핀·진주 장식 · 목 리본 · 신발 리본 · 양갈래 리본.
- 눈·입은 텍스처에 그려져 있음(눈꺼풀/입 지오메트리 없음). 손은 엄지 돌기가 있는 벙어리장갑 형태.
- 단면 렌더 결과: 몸통·머리는 속이 빈 외피, 치마 아래는 평평한 막에 다리가 꽂힌 구조 → **골반/허벅지 연결부가 없음**.

### 수정 내용 (`08_retouch.py`)
| 항목 | 처리 |
|---|---|
| 원본 보존 | 원본 FBX는 읽기만 하고 매번 새로 임포트 |
| 트랜스폼 | 임포트 회전(X 90°) 적용, 원점 = 발 사이 바닥, 높이 정확히 1.000 m |
| UV·텍스처 | 기존 UV와 텍스처 연결 그대로 유지, JPG → PNG |
| 리메시/디시메이트 | **하지 않음** (원본 정점 5,639개 그대로) |
| 의상 내부 신체 복원 | 치마 속 **속바지(블루머) 메시** 추가(222 정점, 코트 크림색 UV, 윗면 높이 0.258 m) — 앉기/무릎꿇기에서 허벅지가 들려도 치마 속이 비어 보이지 않음 |
| 팔·다리가 의상과 합쳐진 문제 | 종 모양 소매가 코트 옆면에 부풀어 붙은 형태(독립 튜브 아님). 다리·손은 원래 별도 덩어리. 소매는 3장의 "망토형 넓은 웨이트"로 처리 (메시 절개·복제 방식은 원본 삼각형 경계가 불규칙해 코트에 구멍이 생겨 채택하지 않음) |
| 관절 토폴로지 | 팔꿈치·무릎·어깨 정점 밀도(가장자리 12~19 mm)로 변형 테스트 통과 → 추가 분할 불필요 판단 |
| 눈 깜빡임·표정 | 눈꺼풀·속눈썹선·입 패치 지오메트리(466 정점)를 얼굴 표면에 투영해 추가, 기본 상태에서는 표면 안쪽으로 접혀 보이지 않음 |
| 부위 라벨 | 정점 그룹 `PART_*`(웨이트 계산용, 내보낼 때 제거) |

최종 메시: 6,327 정점 / 7,045 면 (Unity에서 UV 분할 후 8,607 정점, 삼각형 11,583), 서브메시 1, 머티리얼 1 → 드로우콜 1.

### 표정 블렌드셰이프 (검수: `renders/sheet_face_keys.png`)
`Blink_L`, `Blink_R`, `Blink`(양쪽), `Eyes_Happy`(^^ 눈웃음), `Eyes_Sleepy`(반쯤 감김), `Mouth_Smile`(‿), `Mouth_Open`(o), `Mouth_Happy`(D자).
- 눈꺼풀 색은 눈 주위 피부 텍셀을 샘플링해 맞춤. 근접 화면에서는 눈꺼풀 테두리가 아주 약하게 보이지만 게임 카메라 거리에서는 구분되지 않음.
- 발견·수정한 문제: (1) 투영용 BVH 법선이 0이라 패치가 표면에 묻혀 조각나 보임 → 법선 갱신. (2) Blender 5.2는 새 셰이프키를 값 1.0으로 만들어 모든 표정이 켜져 있었음 → 생성 후 0으로 초기화.

---

## 3. 리깅 (`rigdef.py`, `10_rig.py`)

### 본 구조 (디폼/내보내기 본 56개)
| 구분 | 본 |
|---|---|
| Humanoid 필수/선택 | Hips, Spine, Chest, Neck, Head, Left/Right Shoulder·UpperArm·LowerArm·Hand, Left/Right UpperLeg·LowerLeg·Foot·Toes |
| 손가락 (미튼 구조) | Thumb Proximal/Intermediate, Index Proximal/Intermediate (네 손가락을 Index 하나로 묶음) — Unity 손가락 머슬로 매핑됨 |
| 머리카락 | Hair_Front, Hair_Back_01/02, Hair_Side_01/02_L/R |
| 양갈래·리본 | Twintail_01/02_L/R, TailRibbon_L/R, HeadBow(머리 리본) |
| 치마·망토(코트) | Skirt_Front, Skirt_FrontSide_L/R, Skirt_Side_L/R, Skirt_BackSide_L/R, Cape_01/02 |
| 소켓 | LeftHand_Socket, RightHand_Socket (+Y 손 앞, +Z 위, 원점=쥐는 점), Carry_Socket (가슴 앞, 양손 아이템·고양이) |
| 루트 | Root (바닥 원점, In-place) |

- 안경·하트핀·진주핀·밀이삭핀·진주 장식·얼굴 패치는 Head 100% → 머리를 그대로 따라감. 머리 리본은 HeadBow 본(약한 흔들림).
- 눈/턱 본은 없음(표정은 블렌드셰이프). Unity 자동 매핑이 옆머리·리본 본을 눈/턱에 잡던 문제를 빌더에서 제거.

### IK/FK
- 팔·다리 모두 IK 체인(2본) + 극(pole) 컨트롤 + 손/발 회전 복사. `Root` 본의 커스텀 프로퍼티 `ik_leg_L/R`, `ik_arm_L/R`(0=FK, 1=IK)가 드라이버로 영향도 조절 → 애니메이션 중 전환 가능.
- 컨트롤 본(`CTRL_Foot_IK_*`, `CTRL_Knee_Pole_*`, `CTRL_Hand_IK_*`, `CTRL_Elbow_Pole_*`)은 비디폼이라 FBX에서 제외됨(`use_armature_deform_only`).
- 극 각도는 레스트 포즈를 IK로 재현했을 때 오차가 최소가 되도록 자동 산출(다리 90°, 팔 −89/−91°, 오차 < 0.1 mm).

### 웨이트 페인팅
부위(아일랜드)별로 후보 본을 제한한 거리 기반 웨이트 + 같은 부위 안 라플라시안 스무딩 + 최대 4본/정규화.
- 소매/코트 옆면(재작업): 팔 축 기준 축 방향·반경·높이에 따라 팔 영향이 15~20 cm에 걸쳐 부드럽게 줄어드는 필드 + 스무딩 8회. 코트 옆자락이 망토(배트윙)처럼 팔을 따라가 변형이 넓게 분산됨. 코트 본체 후보에서 위팔 본 제외.
- 머리: 얼굴 정면은 Head 100%로 고정(표정 패치와 어긋나지 않게), 앞머리·뒷머리·옆머리·양갈래는 높이에 따라 점진.
- 치마/코트: 엉덩이 아래 영역만 치마 본 후보, 등쪽은 Cape 본.

### 관절 변형 검수 (`11_deform_test.py`, `12_deform_zoom.py`)
팔 내림/앞으로/위로, 앉기, 쪼그리기, 무릎꿇기, 상체 비틀기 포즈를 정면·측면 확대 렌더로 확인.
- **발견 1**: 팔을 움직이면 손만 이동하고 소매 바깥쪽이 몸통에 묶여 따라오지 않음 → 소매 영역 판별 웨이트로 수정.
- **발견 2 (사용자 피드백, 11/30)**: 팔 부위 메시가 늘어남. 측정 결과 팔 주변 변 길이가 레스트 대비 최대 7.4배, 소매 아랫면과 코트 옆면 사이 3 cm 전환 띠에 막처럼 몰려 늘어남 → 소매 절개/복제를 시도했으나 원본 경계가 불규칙해 코트에 구멍 발생 → 원래 토폴로지로 되돌리고 넓은 망토형 웨이트로 재작업. 대기·걷기·손 흔들기에서 막 현상 제거(`renders/arm_fix_before_after.png`).
- **발견 3 (사용자 피드백, 11/30)**: 팔을 뻗을 때 코트 옆면에 갈색 얼룩. 해당 픽셀에서 광선을 역추적한 결과 텍스처가 아니라, 코트 옆자락이 들리며 열린 몸통 안쪽으로 보이는 **블루머 윗면(드레스 갈색 단색)**이었음 → 블루머를 코트 크림색 텍셀로 바꾸고 윗면을 1.7 cm 낮춤. 재렌더에서 얼룩 사라짐. 팔을 70° 이상 앞으로 뻗는 동작(Carry, Drink)에서는 코트 옆자락이 따라 들리며 가슴 앞 겨드랑이 쪽 일부 면이 늘어남(남은 한계, 9장).
- 남은 한계: 팔을 60° 이상 내리면 코트 앞자락 모서리와 소매가 약간 겹침 → 애니메이션의 팔 내림 각도를 36~40°로 제한.

---

## 4. 애니메이션 (`animlib.py`, `poses.py`, `clips_*.py`)

### 제작 방식
- 30 fps. 키 포즈를 신체 기준 의미 파라미터(앞으로/옆으로/비틀기/굽힘…)로 정의하고 Catmull-Rom 보간(루프는 순환 보간) + 절차적 오버레이(호흡·흔들림·쓰다듬기 등) → 모든 본을 매 프레임 베이크. 오브젝트 이동이 아닌 **본 기반**이며 각 클립은 별도 Action.
- 걷기/달리기는 발 IK 위치를 해석적으로 계산: 지지발이 일정 속도로 뒤로 이동 → **게임 이동 속도를 고유 속도에 맞추면 미끄러짐 0**. 뒤꿈치 들기 때는 발끝이 바닥에 남도록 발목을 들어 올림.
- 후행 움직임: 머리카락·양갈래·리본·치마·망토 본을 스프링-댐퍼(부위별 강성/감쇠/중력/최대 각)로 시뮬레이션해 베이크. 루프 클립은 3회 시뮬레이션 후 마지막 주기를 사용하고 끝 프레임을 첫 프레임에 맞춤.
- 치마 관통 방지: 허벅지가 앞으로 올라가는 각도에 비례해 앞·옆 치마 본을 바깥으로 들어 올림(앉기·무릎꿇기·쪼그리기).
- 손 도달 보정: 프레임마다 어깨 위치를 평가해 IK 손 목표를 팔 길이(0.143 m) 안으로 자동 보정 → 팔이 다 펴져 손이 소품에 덜 닿는 프레임 0.
- 표정: 각 클립에 블렌드셰이프 커브 8개 포함(깜빡임, 눈웃음, 먹기/마시기 입 모양 등).

### 클립 목록 (요청 36종 + 상태 연결용 추가 2종 `Kneel_Idle`, `Kneel_Up`, `Lie_Down`)

> 루트 기준: floor = 바닥, seat = 좌석 윗면, bed = 매트리스 위 누운 점, *_blend = RootBlend 커브로 두 점 사이를 게임이 보간.
> 검수값: 바닥 관통(mm, 실제 변형된 신발/다리 메시 최저점) / 손 도달 오차(mm).

| 클립 | 길이 | 반복 | 루트 기준 | 소품 | 애니메이션 이벤트 | 검수값 |
|---|---|---|---|---|---|---|
| Idle | 3.00s | 루프 | floor |  |  | 1.27 / 0.0 |
| Idle_Relax | 4.00s | 루프 | floor |  |  | 5.62 / 0.0 |
| Walk | 0.67s | 루프 | floor |  | Footstep ×2 | 2.87 / 0.0 |
| Run | 0.47s | 루프 | floor |  | Footstep ×2 | 5.22 / 0.0 |
| Turn_Left | 0.80s | 1회 | floor (루트 회전) |  |  | 2.17 / 0.0 |
| Turn_Right | 0.80s | 1회 | floor (루트 회전) |  |  | 2.08 / 0.0 |
| Sit_Down | 1.50s | 1회 | seat_blend |  | RootBlend 커브 | 0 / 0.0 |
| Sit_Idle | 4.00s | 루프 | seat |  |  | 0 / 0.0 |
| Sit_Drink | 3.20s | 1회 | seat | Mug |  | 0 / 0.0 |
| Sit_Eat | 3.20s | 1회 | seat | Cookie |  | 0 / 0.0 |
| Stand_Up | 1.40s | 1회 | seat_blend |  | RootBlend 커브 | 0 / 0.0 |
| Lie_Down *(추가)* | 1.60s | 1회 | bed_blend |  | RootBlend 커브 | 0 / 0.0 |
| Sleep | 4.00s | 루프 | bed |  |  | 0 / 0.0 |
| Wake_Up | 3.20s | 1회 | bed_blend |  | RootBlend 커브 | 0 / 0.0 |
| Stretch | 2.67s | 1회 | floor |  |  | 3.53 / 0.0 |
| Pick_Up | 1.47s | 1회 | floor | LogPair | PropAttach | 1.22 / 0.0 |
| Carry | 2.00s | 루프 | floor | LogPair |  | 0.61 / 0.0 |
| Put_Down | 1.47s | 1회 | floor | LogPair | PropDetach | 1.23 / 0.0 |
| Kneel_Down | 1.00s | 1회 | floor |  |  | 2.61 / 0.0 |
| Kneel_Idle *(추가)* | 3.00s | 루프 | floor |  |  | 0 / 0.0 |
| Kneel_Up *(추가)* | 0.93s | 1회 | floor |  |  | 2.56 / 0.0 |
| Add_Firewood | 1.73s | 1회 | floor | LogPair | PropDetach, InteractionHit(LogIntoFire) | 0 / 0.0 |
| Light_Fire | 2.60s | 1회 | floor | Match | InteractionHit(Spark×3, Ignite 1.47s) | 0 / 0.0 |
| Roast_Food | 2.00s | 루프 | floor | Skewer |  | 0 / 0.0 |
| Flip_Food | 1.00s | 1회 | floor | Skewer | InteractionHit(Flip) | 0 / 0.0 |
| Eat_Food | 2.80s | 1회 | floor | Skewer | InteractionHit(Bite) | 0.94 / 0.0 |
| Pour_Drink | 2.67s | 1회 | floor | Mug(왼손), Kettle(오른손) | PourStart, PourEnd | 0.0 / 0.0 |
| Drink | 2.67s | 1회 | floor | Mug | InteractionHit(Sip) | 0.0 / 0.0 |
| Pet_Cat | 3.87s | 1회 | floor |  | PetStart, PetEnd | 2.61 / 0.0 |
| Feed_Cat | 3.87s | 1회 | floor | Treat | OfferTreat, PropDetach, CatEat | 2.61 / 0.0 |
| Hold_Cat | 3.00s | 루프 | floor | CatHeld(Carry_Socket) |  | 0.88 / 0.0 |
| Play_With_Cat | 4.20s | 1회 | floor | Wand |  | 6.46 / 0.0 |
| Read_Book | 4.00s | 루프 | floor | BookOpen | PageTurn | 0.0 / 0.0 |
| Open_Book | 1.40s | 1회 | floor | BookClosed→BookOpen | PropSwap | 0.0 / 0.0 |
| Close_Book | 1.33s | 1회 | floor | BookOpen→BookClosed | PropSwap | 0.0 / 0.0 |
| Look_Out_Window | 4.00s | 루프 | floor |  |  | 0 / 0.0 |
| Write_Desk | 3.00s | 루프 | seat | Pen |  | 0 / 0.0 |
| Wave | 2.13s | 1회 | floor |  |  | 0.65 / 0.0 |

### 수치 품질 기준과 결과 (`16_validate.py`, 38개 전 클립)
| 기준 | 결과 |
|---|---|
| 걷기/달리기 발 미끄러짐 | 지지발 수평 속도가 프레임마다 일정(Walk 0.375 m/s, Run 1.241 m/s, 최소=최대) → 같은 속도로 이동하면 미끄러짐 0 |
| 다리 IK 도달 오차 | 최대 1.0 mm (Stretch 까치발) |
| IK 손 해 오차 | 0 mm (목표가 팔 길이를 넘으면 프레임별로 도달 가능 지점으로 보정 — 팔이 다 펴져 튀는 프레임 0) |
| 세계 물체 접촉 오차 (의도한 접촉점 대비 실제 손목, `19_contact_report.py`) | 책상 ≤ 8.5 mm, 창틀 ≤ 15 mm, 고양이 쓰다듬기 ≤ 15 mm, 간식 주기 ≤ 7 mm, 줍기/내려놓기 접근 구간 최대 25 mm(잡는 프레임은 도달점에 맞춤). 몸 기준 제스처(컵을 턱 앞으로, 책장 넘기기, 꼬치 돌리기)는 팔 길이 한계로 2~4 cm 몸 쪽으로 당겨짐 — 소품은 손 소켓에 붙어 있어 손과 어긋나지 않음 |
| 바닥 관통(신발/다리 메시) | 최대 6.5 mm (무릎꿇기 중 신발 밑창 접지), 걷기 2.9 mm, 달리기 5.2 mm |
| 루프 이음매 | 루프 13종 모두 첫/끝 프레임 차이 0 |

### 검수 중 발견·수정한 애니메이션 문제
1. 액션을 바꿀 때 키가 없는 채널(컨트롤 위치)이 이전 액션 값으로 남음 → 모든 본의 위치/회전을 항상 키로 기록, 액션 교체 시 포즈 리셋.
2. 무릎꿇기 전환에서 발끝이 바닥을 30 mm 파고듦 → "까치발 쪼그려앉기 → 발끝 세워 무릎 대기 → 발등 펴며 앉기" 경로로 재설계(2.6 mm).
3. 쪼그려 앞으로 숙여 고양이를 쓰다듬으면 큰 머리가 고양이를 덮어 관통 → 고양이를 오른쪽 앞에 두고 무릎 꿇어 쓰다듬는 구성으로 변경.
4. 여러 상호작용에서 손 목표가 팔 길이를 1~4 cm 초과 → 프레임별 자동 도달 보정 + 줍기·고양이·책상·창틀은 실제 도달 지점을 측정해 접촉점과 세트 배치 규격을 그 위치로 확정.
5. 까치발 동작 발끝 관통 5.6 mm → 발목 들림량 보정(2~3.5 mm).
6. 세트 간섭(검수 렌더·메시 수치 측정): 창밖 보기에서 머리가 창면을 8 mm 넘음, 책상 쓰기에서 숙인 얼굴이 책상면 아래 2.2 cm, 벽난로 정면에 머리가 닿음, 창틀·책상에서 손이 최대 4.6 cm 떠 있음 → 숙임 각도와 손 목표를 조정하고 세트 거리 규격(5장)을 확정.

---

## 5. 게임 쪽 배치 규칙 (애니메이션이 가정하는 기하)

SD 비율 때문에 팔(어깨→손목 0.148 m)이 매우 짧고 머리가 가슴 앞을 덮는다. 아래 값으로 오브젝트/앵커를 맞춰야 손 접촉이 정확하다. (캐릭터 루트 기준, 정면 +Z, 오른쪽 +X — Unity 좌표)

| 상황 | 기준 |
|---|---|
| 의자 | 루트 = 좌석 윗면 점, 좌석 앞 모서리는 루트에서 앞으로 0.075 m. 진입은 좌석 0.16 m 앞에서 등지고 섬 → `Sit_Down`의 RootBlend(0→1)로 서는 점→좌석 점 보간 |
| 침대 | 침대 발치 모서리에 앉음(`Sit_Down`) → `Lie_Down`의 RootBlend로 누운 점까지 보간. 누우면 머리가 루트의 −Z 쪽 |
| 무릎꿇기(벽난로) | 벽난로 정면이 루트에서 앞으로 **0.5 m 이상**(숙일 때 머리 여유). 손은 앞 0.19~0.2 m·높이 0.16 m까지 → 장작은 `OnPropDetach` 시점에 게임이 포물선으로 화실에 던짐(interactions.json 사양과 동일), 성냥 불꽃도 이벤트 시점에 화실에 생성 |
| 줍기/내려놓기 | 물건 윗면 높이 약 0.16~0.17 m(바구니·상자 위), 앞 0.2~0.22 m (잡는 손목 ±0.047, 앞 0.19, 높이 0.176). 바닥(0 m)은 팔이 닿지 않음 |
| 고양이 | 고양이가 캐릭터 **오른쪽 앞**(오른쪽 0.19 m, 앞 0.08 m)에서 캐릭터를 보고 앉음, 머리 윗면 높이 약 0.2 m (쓰다듬는 손목 위치 오른쪽 0.165 m·앞 0.076 m·높이 0.21 m) |
| 창문 | 창턱 높이 약 0.44 m, 창턱 앞 모서리가 루트에서 앞 **0.16 m**(손 접촉 오차 ≤ 15 mm), 창/벽 면은 **0.47 m 이상**(머리 최전방 0.436 m) |
| 책상 | 좌석 윗면 기준 책상 높이 **+0.215 m**, 앞 모서리 **0.15 m**(배가 닿는 거리, 손 오차 ≤ 8.5 mm, 얼굴과 책상면 여유 4 cm) |
| 이동 속도 | 고유 속도 Walk 0.375 m/s, Run 1.241 m/s (키 1 m). `PlayerAnimator.SetMoveSpeed`가 더 빠른 속도에서는 재생 속도를 올려 발을 맞춤 |

**키에 대한 주의**: 요청대로 키 1 m로 제작했지만 `Handoff/HANDOFF.md`와 `scene_layout.json`(좌석 0.5 m, 이동 3.2 m/s)은 키 1.48 m 캐릭터 기준이다. 리그·클립은 스케일에 무관하므로 프리팹을 1.48배로 키우면 그대로 맞고(고유 속도도 1.48배 — `PlayerAnimator`가 스케일을 반영), 1 m로 쓰려면 좌석 높이·이동 속도를 위 표 기준으로 조정해야 한다.

---

## 6. Unity 연동 검증 (배치 모드 실측)

사용 중인 에디터가 프로젝트를 열고 있어, 같은 스크립트·에셋을 복사한 임시 검증 프로젝트에서 `AmberGirlCharacterBuilder.BuildFromCommandLine`을 실행했다.

| 항목 | 결과 |
|---|---|
| Humanoid Avatar | `isValid = true`, `isHuman = true`. 필수 본 + 어깨·가슴·목·발가락·손가락(엄지/검지 2마디) 매핑. 자동 매핑의 두 가지 오류를 빌더가 교정: 눈/턱에 옆머리·리본 본이 잡힘 → 제거, **Chest가 빠져 가슴 회전이 버려짐**("Chest is inbetween humanoid transforms… discarded" 경고 38건) → 명시 매핑 후 경고 0 |
| 임포트 경고 | 남은 것은 다리 본의 미세 스케일 잡음("scale animation will be discarded", 값 ≈ 1.0)뿐 — 동작에 영향 없음 |
| 정면 방향 | 발끝이 **+Z**, 왼손이 −X → 프로젝트 규격(로컬 +Z 정면)과 일치. (첫 검증에서 −Z로 나와 내보내기 시 리그를 Z축 180° 회전하도록 수정 후 재검증) |
| 크기 | 바운딩 높이 1.000 m (바닥 −0.047은 치마 아래 블루머가 아니라 발 밑창 곡면) |
| 메시 | 정점 8,607 / 삼각형 11,583 / 본 56 / 서브메시 1 / 블렌드셰이프 8 |
| 클립 | 38개 모두 Humanoid 모션, 머슬 커브 130 + 보조 본 Transform 커브 260 + 블렌드셰이프 커브 8 (RootBlend 클립 4개는 커브 +1) |
| 클립 설정 | 루프 13종 loopTime, Turn 2종만 루트 회전 허용, 나머지 루트 회전/높이/위치 고정(In-place), 이벤트 25개·RootBlend 커브(Sit_Down/Stand_Up/Lie_Down/Wake_Up) 적용 확인, 컴파일 오류 0 |
| 컨트롤러 | 레이어 2 (Base, UpperBody), 파라미터 36, 상태 38 |
| 소켓 | LeftHand_Socket / RightHand_Socket / Carry_Socket 존재 |

### 임포트 설정 (`Editor/AmberGirlImporter.cs`, 대상 `Art/Characters/AmberGirl/`만)
Humanoid, 축 변환 굽기, 메시 압축 Medium, 4본 스킨, Read/Write 끔, 블렌드셰이프 임포트, 애니메이션 압축 Optimal, 텍스처 WebGL 1024. 기존 `FbxImportPostprocessor`(Art/Models 전용)와 겹치지 않음.

---

## 7. Animator Controller · 런타임 컴포넌트

메뉴 **Amber Days ▸ Character ▸ Build Player Character** 한 번으로 재임포트 → 머티리얼(`M_AmberGirl`, URP Lit, 양면) → 컨트롤러 → 프리팹을 만든다. **Validate Player Character**는 리포트를 다시 쓴다.

**Base 레이어**
- `Locomotion` 1D 블렌드트리(MoveSpeed: Idle 0 / Walk 0.375 / Run 1.2405, 재생 배속 LocoSpeedMul)
- 서기 1회 동작(트리거 = 클립 이름): Turn_Left/Right, Stretch, Wave, Pick_Up, Put_Down, Eat_Food, Pour_Drink, Drink, Pet_Cat, Feed_Cat, Play_With_Cat → 끝나면 Locomotion
- 반복 상태: Idle_Relax(`Relax`, 움직이면 해제), Look_Out_Window, Hold_Cat (`Leave`로 종료), Open_Book → Read_Book → Close_Book
- 서브스테이트 **Seated**: Sit_Down → Sit_Idle ⇄ Sit_Drink / Sit_Eat / Write_Desk, Sit_Idle → Lie_Down → Sleep → Wake_Up → Sit_Idle, Stand_Up → Locomotion
- 서브스테이트 **Kneel**: Kneel_Down → Kneel_Idle ⇄ Add_Firewood / Light_Fire, Roast_Food ⇄ Flip_Food, Kneel_Up → Locomotion

**UpperBody 레이어** (팔·손가락 마스크): `Carrying`/`HoldingCat`이 켜지면 Carry/Hold_Cat 자세를 걷기·달리기 위에 덮음.

**컴포넌트 (`Scripts/Player/`)**
- `PlayerAnimator` — `SetMoveSpeed(m/s)`, `Play(Action)`, `Leave()`, `SetCarrying/SetHoldingCat`, `RootBlend`(좌석·침대 보간값), Turn 클립 루트 회전만 적용.
- `CharacterFace` — 무작위 깜빡임(2.2~5초)과 `SetExpression(Smile/Happy/Sleepy/Surprised)`, 클립 표정과 max로 합성.
- `CharacterSockets` — 소켓 Transform, `Attach/Detach`, 애니메이션 이벤트 `OnPropAttach/OnPropDetach/OnPropSwap/OnInteractionHit/OnFootstep`을 C# 이벤트로 전달.

**웹 성능**: 스킨드 메시 1개·머티리얼 1개(드로우콜 1), 4본 스킨, 컬링 시 Transform 업데이트 생략, 텍스처 WebGL 1024, 애니메이션 Optimal 압축.

---

## 8. 사용자 확인이 필요한 것

1. **열려 있는 Unity 에디터에서 `Amber Days ▸ Character ▸ Build Player Character`를 한 번 실행**해 주세요. FBX는 이미 프로젝트에 복사돼 있지만, Avatar 매핑 정리와 클립 설정(루프·이벤트·커브)은 이 메뉴가 `.meta`에 기록합니다. 검증 프로젝트에서는 같은 메뉴가 오류 없이 통과했습니다.
2. 캐릭터 키 1 m와 기존 씬 데이터(1.48 m 기준) 중 어느 쪽에 맞출지 결정이 필요합니다(5장).
3. 플레이어 이동/상호작용 코드(`PlayerController`, `ActionRunner`)는 HANDOFF 4단계 범위라 이번 작업에는 넣지 않았고, 위 컴포넌트 API로 연결하면 됩니다.

## 9. 알려진 한계
- 눈꺼풀은 단색 피부 텍셀이라 아주 가까이서 보면 경계가 약하게 보임.
- 팔을 60° 이상 내리면 코트 앞자락 모서리와 소매가 겹침(클립에서는 쓰지 않음).
- 소매가 코트와 한 덩어리라 팔을 크게 앞으로 뻗으면(Carry·Drink·Pour_Drink) 코트 옆자락이 따라 들리고 앞 겨드랑이 부근 면이 늘어남. 완전히 없애려면 소매를 독립 튜브로 다시 모델링해야 함(수작업 모델링 권장).
- 무릎꿇기·놀아주기에서 신발 밑창이 최대 6.5 mm 바닥에 묻힘(치마에 가려 거의 보이지 않음).
- 검수 영상은 Workbench 렌더(텍스처+스튜디오 조명)이며 소품·가구는 회색/단색 대용 모델.

## 10. 다시 만들기
```
blender -b --factory-startup -P 08_retouch.py      # 리터칭 → blend/01_retouched.blend
blender -b --factory-startup -P 10_rig.py          # 리그·웨이트 → 02_rigged.blend
blender -b --factory-startup -P 13_animate.py -- --fresh   # 38개 클립 베이크 → 03_animated.blend
blender -b --factory-startup -P 16_validate.py     # 수치 검수
blender -b --factory-startup -P 15_review.py       # 검수 시트
blender -b --factory-startup -P 18_videos.py ; blender -b -P 18_videos.py -- --concat   # 검수 영상
blender -b --factory-startup -P 17_export.py       # FBX/blend 산출물 + Unity 폴더로 복사
```
