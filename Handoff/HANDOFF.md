# Amber Days — Unity URP 인수인계 (Claude Code용)

> **Claude Code에게:** 이 문서를 처음부터 끝까지 읽은 뒤 **1단계부터 순서대로** 진행해 주세요. 단계마다 "완료 확인"을 통과하면 사용자에게 짧게 보고하고 다음 단계로 넘어갑니다. 수치는 모두 같은 폴더의 JSON 파일에 있으니 이 문서에 옮겨 적지 말고 파일에서 읽으세요.

## 0. 이 프로젝트가 무엇인가

- 가을 숲속 아늑한 집 **내부**를 정사영 쿼터뷰 디오라마로 보여 주는 3D 힐링 게임이에요.
- 경쟁, 전투, 시간제한이 없어요.
- 플레이어(직접 그린 캐릭터)가 집 안을 걸어 다니며 가구와 상호작용해요.
  - 벽난로에 불 피우기, 오븐·벽난로에서 간식 굽기, 차 끓여 마시기
  - 고양이 쓰다듬기와 간식 주기, 침대에서 자기, 다이어리 쓰기, 이젤에 그림 그리기
- 가구 재배치와 낮밤 순환이 있어요.
- Three.js 프로토타입이 완성돼 있고(`reference/index.html`), 이걸 **Unity URP로 다시 구현**하는 게 목표예요.
- 임시 가구를 사용자가 준비한 **FBX 모델로 자동 교체**하는 파이프라인도 만들어요.

### 반드시 지킬 사용자 결정사항

| 결정 | 내용 |
|---|---|
| 넣지 않을 것 | 재화, 퀘스트, 레벨, 대시보드, 카드형 UI. 포트폴리오 기능도 제거됨 |
| 상호작용 연출 | UI 메시지만 띄우지 말고 캐릭터와 오브젝트가 실제로 움직여야 함 |
| 색감 | 크림색, 짙은 목재색, 올리브색, 말린 단풍색. 정교한 미니어처 인형의 집 분위기 |
| UI 스타일 | 원목 테두리 + 크림색 종이 + 리본 제목 + 둥근 원목 닫기 버튼. 글씨는 둥근 고딕(Jua 계열), 일기 본문은 손글씨(Gaegu 계열) |
| 화면 구성 | 우측 상단에 버튼 2개(가구 배치, 시간), 좌측 하단에 조작 안내, 화면 하단 중앙에 상호작용 안내. **상단 상태 바나 하단 메뉴 바를 새로 만들지 말 것** (사용자가 명시적으로 거절함) |
| 타이틀 | 접속하면 바로 실내가 보임. 타이틀 화면도 제목 문구도 없음 |

## 1. 폴더 내용

| 파일 | 내용 |
|---|---|
| `HANDOFF.md` | 이 문서 |
| `scene_layout.json` | 방 크기, 벽, 창문, 고정 가구, 이동 가능한 가구 23개(위치·회전·크기·충돌·조명), 좌석, 고양이 잠자리, 상호작용 지점, 소품 위치, 카메라, 조명 키프레임, 팔레트, 바깥 나무 |
| `interactions.json` | 상호작용 18종의 조건, 프롬프트 문구, 시간대별 이벤트, 고양이 상태머신, 다이어리 스탬프, 저장 데이터 형식, 가구 편집 규칙 |
| `fbx_mapping.csv` | 가구·소품 id ↔ FBX 파일 매핑표. 사용자가 보낸 `export_fbx` 묶음(55종) 기준으로 채워 둠. `include`(yes/ask/keep), 로컬 회전, 둘 위치 제안, 다시 계산할 앵커가 적혀 있음 |
| `reference/index.html` | 동작 기준 프로토타입. 브라우저로 열어 비교하세요. 코드 상단 주석에 모듈 ↔ Unity 대응표가 있음 |

## 2. 좌표 변환 (가장 중요)

- `scene_layout.json`의 **`unity`, `unity*`로 시작하는 필드는 이미 Unity 좌표로 변환된 값**이에요. 그대로 쓰면 돼요.
- 변환 규칙: `unity = (-three.x, three.y, three.z)`, `unity.rotY = -three.rotY`
- 1 unit = 1m. 캐릭터 키는 약 1.48m예요.
- 모든 모델의 **정면은 로컬 +Z**예요.
- 바닥 윗면은 y = 0이에요. 방 바닥 범위는 x −6.3 ~ 6.0, z −5.0 ~ 5.3이에요.
  - 벽 2면: 뒤쪽 벽 z = −5, 옆 벽 x = +6
  - 열린 면: −X 쪽과 +Z 쪽(카메라 쪽)
- 카메라는 정사영이고 오일러 각 (35.5, 135, 0)이에요. 열린 두 면 쪽에서 방 구석을 내려다봐요.

## 3. 권장 Unity 구조

```
Assets/AmberDays/
  Data/            scene_layout.json, interactions.json, fbx_mapping.csv (TextAsset로 복사)
  Art/Models/      사용자 FBX (Imported/ 하위에 정리)
  Art/Placeholders/ 임시 모델 프리팹
  Prefabs/Furniture/  가구 프리팹 (Placeholder 또는 FBX 래핑)
  Scripts/
    Core/       GameBootstrap, SaveService, TimeOfDay, CameraRig
    Player/     PlayerController, PlayerPoseAnimator, ActionRunner, HeldItem
    Interaction/ IInteractable, PlayerInteractor, Seat, interactables별 컴포넌트
    World/      FurnitureInstance, FurnitureRegistry, ColliderBuilder, FirePlace, Oven, Kettle, Curtain, Mug
    Cat/        CatBrain, CatSleepSpot
    UI/         DiaryPanel, PaintPanel, EditBar, PromptView, TopRightButtons (UI Toolkit)
    Editor/     SceneLayoutImporter, FbxFurnitureSwapper, FbxImportPostprocessor
  Scenes/Cottage.unity
```

| 모듈 | 역할 |
|---|---|
| `FurnitureInstance` | id, 기본 배치, 로컬 충돌 정의, 앵커(좌석·소품·고양이 잠자리·조명)를 가짐. 옮기면 `OnMoved` 이벤트로 의존 대상 갱신 (프로토타입의 `furn()` + `hooks`) |
| `ActionRunner` | 상호작용 하나 = 시간축 액션. moveTo, faceTarget, 시각별 이벤트, 포즈 오버라이드. Timeline이나 코루틴으로 구현해도 됨 |
| `PlayerInteractor` | 대상 고르는 규칙은 `interactions.json` → `targetSelection` |

## 4. 단계별 작업

### 1단계 — 프로젝트 점검
- **할 일**
  - Unity 버전, URP, Input System(새/구) 사용 여부를 확인해요.
  - 위 폴더 구조를 만들고 JSON/CSV를 `Data/`로 복사해요.
- **완료 확인:** 컴파일 에러가 없고 빈 `Cottage` 씬이 열림

### 2단계 — 씬 데이터 임포터 (임시 모델로 방 재구성)
- **할 일**
  - `SceneLayoutImporter` 에디터 메뉴를 만들어요(`Amber Days/Build Room From Layout`).
  - 바닥, 벽 2면(창문 구멍 포함), 보이지 않는 지붕(Shadows Only)을 만들어요.
  - 고정 가구와 이동 가능한 가구를 배치해요. 가구는 `sizeMeters` 크기의 박스나 실린더 임시 모델로 둬요.
  - 좌석, 고양이 잠자리, 상호작용 지점을 빈 오브젝트(앵커)로 만들어요.
- **완료 확인**
  - 프로토타입 기본 배치 스크린샷과 가구 위치가 일치해요(카메라 같은 각도에서 비교).
  - 앵커 기즈모가 보여요.

### 3단계 — 카메라·조명·낮밤
- **할 일:** `camera`, `lighting`, `timeOfDay`를 구현해요.
  - 해 경로 공식, 해/달 교차, 앰비언트, 보조광, 실내 조명 켜짐, 노출, 배경 그라데이션
  - 창문 빛줄기(가산 혼합 볼륨)와 먼지 입자, 밤 반딧불, 시간 버튼
- **완료 확인**
  - 15시에 해가 창문으로 들어와 바닥에 창살 그림자가 생겨요.
  - 22시에 실내가 따뜻한 조명으로 읽히고 바깥은 푸르러요.

### 4단계 — 플레이어 이동과 상호작용
- **할 일**
  - 이동: 카메라 기준 WASD, Shift 달리기, 충돌은 원 + 회전 박스
  - `PlayerInteractor`, 프롬프트 UI, 머리 위 마커
  - `interactions.json`의 18종을 전부 구현해요. 이벤트 시각을 지켜요.
  - 좌석과 침대 눕기, 들고 있는 아이템(한 손/양손), 다이어리 스탬프
- **완료 확인:** 장작 → 불 피우기 → 굽기 → 먹기 → 차 끓이기 → 마시기 → 앉기 → 눕기 → 고양이 간식/쓰다듬기를 한 번에 끝까지 플레이할 수 있음

### 5단계 — 고양이
- **할 일:** `CatBrain` 상태머신을 구현해요.
  - 상태: wander, toSleep, sleep, idle, groom, follow, attend, petted, eat, jump
  - 높은 잠자리는 포물선 점프로 오르내려요. 밤에는 잠자리 확률이 올라가요.
- **완료 확인:** 2분 동안 방치해도 끼이지 않고 여러 잠자리를 오가요.

### 6단계 — 가구 편집 · 다이어리 · 그림 · 저장
- **할 일:** `interactions.json`의 `furnitureEdit`, `saveData`대로 만들어요.
  - 그림은 RenderTexture/Texture2D에 브러시로 그리고, 이젤 캔버스 머티리얼에 연결해요.
  - 다이어리: 날짜별 기분 5종, 날씨 4종, 글, 스탬프
- **완료 확인:** 가구를 옮기고 재시작해도 유지돼요. 앉는 자리와 컵 위치도 같이 따라와요.

### 7단계 — FBX 자동 교체 (5장 참고)
- **완료 확인**
  - 메뉴 한 번 실행으로 `include=yes` 항목이 FBX로 바뀌고 4~6단계 기능이 그대로 동작해요.
  - 정면 방향 확인 스크린샷과 `ask` 목록을 사용자에게 보고해요.

### 8단계 — UI 스킨과 마무리
- 1장의 UI 결정사항대로 원목·크림 스타일을 입혀요. 화면 구성은 바꾸지 말 것.

## 5. FBX 자동 교체 규칙

### 5-0. 받은 FBX 묶음 (`export_fbx`, 55종)

- **위치:** 압축을 풀어 `Assets/AmberDays/Art/Models/export_fbx/`에 그대로 넣어요. 동봉된 `FBX_LIST.md`도 같이 둬요.
- **규격** (묶음의 `FBX_LIST.md` 기준)
  - 파일마다 오브젝트 1개, 머티리얼 1개(이름 = FBX 이름)
  - 텍스처 2장 `<이름>_BaseColor.png`, `<이름>_Normal.png`가 같은 폴더에 있음
  - 단위 m, **실제 크기**. 원점은 바닥 가운데
  - 정면은 Blender +Y = Unity +Z. 내보내기 설정: FBX All, Forward -Z, Up Y, Apply Transform
- **정면 방향은 Unity에서 직접 확인이 필요해요.** 첫 교체 후 의자·침대·벽난로가 제 방향을 보는지 스크린샷으로 보고하세요.
- **규격이 아직 덜 된 것** (`include=ask`로 둠, 그대로 쓰지 말 것)
  - `golden_chandelier`: 누워 있음. 세운 뒤 원점을 천장 고리로 옮겨야 함
  - `golden_wall_sconce`, `rose_lantern`: 원점이 벽에 붙는 면이 아님
  - `ornate_stone_fireplace`: 높이 2.67, 굴뚝부 없음. 그 위 벽은 기존 돌 굴뚝 임시 모델을 유지
  - `potted_*`: 1.25m로 키워서 텍스처 밀도가 낮음
- **색감:** 대부분 짙은 원목, 브라운, 구리 톤이라 팔레트와 맞아요. `pink_wooden_bed`만 먼지 낀 장미색이라 다른 가구보다 붉어요. 사용자 결정 전까지 색은 바꾸지 마세요.

### 5-1. 교체 규칙

1. **매핑**
   - `fbx_mapping.csv`의 `fbx_file`을 쓰고, `include` 값에 따라 처리해요.
     - `yes`: 자동 교체·배치
     - `ask`: 사용자에게 목록을 보여 주고 확인받은 뒤 배치
     - `keep`: 임시 모델 유지
   - `fbx_file`이 비어 있으면 임시 모델을 유지해요.
2. **임포트 설정** (`FbxImportPostprocessor`)
   - 이 묶음은 이미 m 단위·Y-up이에요. Scale Factor 1, Convert Units 끔, Bake Axis Conversion 끔.
   - 다른 묶음이 들어올 때를 대비한 안전장치: 높이가 `placeholder_size`의 10배 이상이면 0.01을 적용하고 리포트에 기록해요.
   - 머티리얼을 URP Lit으로 바꾸고 `_BaseColor`/`_Normal` 텍스처를 이름으로 연결해요. Normal 텍스처는 Normal map 타입으로 설정해요.
   - Read/Write 끔, Mesh Compression Low.
3. **피벗:** 원점이 이미 바닥 가운데라 그대로 써요. 래퍼 GameObject 안에 넣고, `local_rotation_y_deg`를 자식에 적용해요. 원본 FBX는 수정하지 않아요.
4. **크기** (`fit_rule = native`)
   - **FBX 크기를 그대로 써요.** 임시 모델 크기에 맞추지 않아요.
   - FBX끼리 실제 크기로 맞춰져 있어서, 늘리면 서로 비율이 깨져요. 캐릭터(키 1.48)와 비율도 이 쪽이 자연스러워요.
   - 결과 크기가 `placeholder_size`에서 ±40% 넘게 벗어나면 리포트에 적기만 하고 그대로 둬요.
5. **위치 보정:** CSV `notes`에 적힌 보정을 적용해요.
   - 직사각형 식탁에 맞춘 의자 재배치
   - 책상 의자를 0.17m 앞으로
   - 넓어진 벽난로 때문에 장작 바구니를 옆으로
6. **앵커 다시 계산** (`anchors_to_recompute`)
   - 좌석 높이: 위에서 아래로 레이캐스트해 쿠션 윗면
   - 머그·간식통·책·스탠드: 상판 윗면
   - 고양이 잠자리: 쿠션 윗면
   - 침대 눕는 높이: 매트리스 윗면 + 0.32
   - 조명: 램프 갓 안쪽(바운딩 박스 위쪽 30% 지점의 중심)
7. **충돌 다시 계산:** 원형 충돌은 바닥 높이 0.05~0.6 구간 가로 단면의 외접원 × 0.85, 박스 충돌은 같은 구간의 AABB. 식탁은 원형에서 박스로 바뀌어요.
8. **움직이는 부품:** 이 묶음은 파일마다 오브젝트가 1개라 분리된 부품이 없어요. 아래처럼 대체해요.
   - 오븐 문, 꺼내 보는 책, 커튼: 임시 부품 유지(FBX 없음)
   - 다이어리: 표지 회전 대신 열 때 `leather_book_b` → `open_book_ginkgo`, 닫을 때 반대로 메시 교체
   - 간식통 `rose_lidded_jar`: 뚜껑 들썩임 대신 통 전체가 통통 튐
   - 주전자 `copper_kettle`: 바운딩 박스에서 가장 튀어나온 쪽 위를 김이 나오는 위치로
   - 머그 3개: 액체 면을 원판 메시로 따로 추가해 비우기/채우기 표현
9. **이젤 캔버스:** 그림이 들어가는 쿼드는 항상 별도로 유지해요(이젤 FBX는 없음).
10. **추가 장식 (`category=extra`)**
    - `include=yes` 15종: 찻주전자·꽃병·접시·촛대·액자·책·램프 등. 지금 있는 임시 장식을 대체하거나 표면 위에 올라가는 소품이에요. `suggested_location`대로 놓아요.
    - 표면 위 소품은 해당 가구를 부모로 붙여, 가구를 옮기면 같이 움직이게 해요.
    - `ask` 항목(큰 새 가구, 바깥 정원용, 규격 미완)은 배치하지 말고 목록만 보고해요.
11. **리포트:** `Assets/AmberDays/fbx_swap_report.md`에 항목별로 교체됨/유지됨/보류(ask)/경고와 적용한 회전·위치 보정을 적어요.
12. **되돌리기:** 메뉴 `Amber Days/Revert Furniture To Placeholders`로 언제든 원복할 수 있어야 해요.

## 6. 참고 사항

- 프로토타입의 절차적 포즈는 Animator로 옮겨요. 걷기는 블렌드 트리, 상호작용은 상체 레이어와 Animation Event로 구현하면 돼요. 포즈 파라미터 이름은 `reference/index.html`의 `P0`와 `Cat.P`를 참고하세요.
- 캐릭터와 고양이도 `fbx_mapping.csv`에 있어요.
  - 캐릭터: 오른손 그립, 가슴 앞, 머리 앵커가 필요해요. 리그 본 매핑은 사용자에게 확인하세요.
  - 고양이: 머리, 꼬리 6마디.
- 모르는 점이 생기면 추측하지 말고 프로토타입을 열어 같은 동작을 확인하세요. 그래도 애매하면 사용자에게 물어보세요.
