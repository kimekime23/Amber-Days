# Amber Days 인수인계 (다른 컴퓨터의 Claude Code용)

마지막 업데이트: 2026-11-30 · 기준 커밋: `3d7d06c` (main, origin과 같음)

## 프로젝트
- 아늑한 오두막 생활 게임. Unity **6000.6.7f1**, URP, UI Toolkit(UXML/USS 없이 C# 코드로 UI를 만듦).
- 씬: `Assets/AmberDays/Scenes/Cottage.unity`(오두막), `Lake.unity`(호숫가 낚시). 오두막 바깥 "호숫가로 가기" 지점으로 오감.
- 색감: 원목·갈색·구리 + 크림, 올리브, 마른 단풍 포인트(`Docs/FBX_REQUEST_ROUND2.md`).
- 사용자는 반말 섞인 한국어를 씀 → **답은 한국어로**. 중간 진행 메시지도 영어로 쓰지 말 것(지적받음).

## 작업 환경 주의
- Unity 에디터가 프로젝트를 열고 있으면 배치 모드가 막힘. 배치 모드를 돌리거나 에디터를 닫기 전에 사용자에게 물어볼 것.
- (원래 컴퓨터 한정) git이 PATH에 없어서 GitHub Desktop 안의 git을 씀. HTTPS 푸시는 Git Credential Manager 로그인 창이 떠야 됨. 다른 컴퓨터면 그 컴퓨터 설정대로.
- 다른 세션이 같은 폴더에서 일했을 수 있으니 커밋 전 `git status`로 내 파일만 커밋.

## UI 구조 (전부 `Assets/AmberDays/Scripts/UI/`)
| 파일 | 내용 |
|---|---|
| `UiKit.cs` | 공용 조각. 색 상수, **종이 태그 버튼**(크라프트지 + 마스킹테이프 조각 + 살짝 기울임, 주황 primary), `SetPressed`, `PaperTag`, `CloseButton`("닫기 ×" 종이 태그), `InkStamp`(원형 고무도장), `WoodWindow`(지금은 거의 안 씀) |
| `HudIcons.cs` | 오른쪽 위 HUD 아이콘: **배경 없는 하얀 선 아이콘** + 하얀 글씨 + 옅은 그림자. 모양: Chair, Sun, Moon, Camera, Star, Brush, Pages, Fish |
| `TopRightButtons.cs` | 오두막 오른쪽 위 줄("tools"): 가구 배치, 시간. `Bar(root)`로 줄을 찾거나 만듦 |
| `PhotoCamera.cs` | 사진 찍기(카메라 아이콘 / P). UI 없이 카메라만 렌더해 640×480 PNG → `photos/`. HudView가 모든 씬에 붙임 |
| `HudView.cs` | 하단 상호작용 안내(타원 알약, 아직 그대로), 대상 위 주황 마름모, **토스트 = 마스킹테이프 조각**(2.2초 뒤 사라짐), 페이드, **낚시 입질 바**(`ShowReel/HideReel`), **입질 "!"**(`ShowAlert`). 낚시 지점이 있는 씬이면 `FishDexPanel`을 붙임 |
| `DiaryPanel.cs` | **가죽 바인더 스크랩북 다이어리**. 황동 링, 바느질, 모서리 덧가죽, 끈. 왼쪽: 큰 날짜(‹ 어제 / 내일 ›), AMBER DAYS 고무도장, 오늘 한 일(테이프 태그), 일기 글(칸 없이 모눈 위). 오른쪽: "오늘의 조각들" 스크랩 장 + DATE 꼬리표. 오른쪽 색 인덱스 탭 4개(스티커·사진·그림·지난 기록) → 옆 서랍에서 **양쪽 쪽에 끌어다 붙이기**, 휠 회전, Shift+휠 크기, 우클릭/밖으로 끌면 떼기. 날짜별 `diary.json` items에 저장 |
| `DiaryStickers.cs` | 벡터 스티커 13종(다이컷 하얀 테두리 + 그림자) |
| `PaintPanel.cs` | **나무 이젤 화면**. 이젤 다리·집게·받침대 위 캔버스(텍스처 640×504, 화면 576×454), 받침대 위 붓 3자루 = 굵기, 엄지 구멍 난 나무 팔레트 위 물감 덩어리 12색. 이젤에 걸 때 그렸으면 `paintings/`에 한 장 모음 |
| `FishArt.cs` | 물고기 벡터 그림(못 잡은 건 그림자) |
| `FishDexPanel.cs` | **호숫가 전용 물고기 도감**(오른쪽 위 "도감" 아이콘). 4종 카드 |
| `FurnitureEditor.cs` | 가구 배치 모드(하단 바, 종이 태그 버튼) |

기타:
- `Interaction/FishingSpot.cs`: 낚시. 던지기 → 기다림 → 입질("!" + **초록칸 입질 바**, 바늘이 초록칸일 때 E, 3.2초, 큰 물고기일수록 칸 좁고 빠름) → **물고기 도감 카드**(모눈 크라프트, 클립, 이름 로고, 자 눈금, 처음 낚음/새 기록 도장). 낚시 중 카메라 확대(`fishingZoom` 2.6, `CameraRig.focusOverride/zoomOverride`).
- `Core/FishBook.cs`: 물고기 4종 목록·난이도(`hard`)·줄무늬.
- `Core/SaveService.cs`: `Application.persistentDataPath`(Windows: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Amber Days`) 아래 `diary.json`(text, mood, weather, ev, items), `layout.json`, `painting.png`, `photos/*.png`, `paintings/*.png`, `fish.json`(마리 수·최대 크기·처음 잡은 날).

## 사용자 취향 (지금까지 정해진 것)
- 버튼: **B안 종이 태그**(크라프트지 + 마스킹테이프). 바꾸기 전에 물어볼 것.
- HUD 아이콘: 배경 없는 하얀 아이콘.
- 다이어리: 레퍼런스는 가죽 바인더 도감/스크랩북. "일기장 같다", "양식 같다"는 싫어함. **기분·날씨는 필요 없다고 해서 뺌**(데이터 필드는 남아 있음).
- 타원 모양(알약)은 구리다고 함 → 토스트는 마스킹테이프로 바꿈. **하단 상호작용 안내 알약은 아직 타원**이라 다음 후보.
- 물고기 도감은 낚시 맵에서만.

## 확인 방법
- 개발 기능은 전부 **디버그 창**(상단 메뉴 `Amber Days/디버그 창` 하나)에 버튼으로 모음. 사용자가 상단 메뉴가 늘어나는 걸 싫어함 → 새 기능도 `[MenuItem]` 대신 `AmberDaysDebugWindow`에 버튼으로 추가.
- 디버그 창 "점검 → 다이어리 UI"(Play 중) 또는 배치:
  ```
  Unity.exe -batchmode -projectPath <프로젝트> -executeMethod AmberDays.EditorTools.DiaryUiTest.RunBatch -shotDir <폴더> -logFile <폴더>\log.txt
  ```
  HUD·사진·그림 모으기·다이어리 끌어다 붙이기·휠·떼기·저장·호숫가 사진·토스트 사라짐·낚시 한 판·카메라 확대·도감까지 25항목 + UI 합성 스크린샷. 끝나면 저장 데이터(diary, painting, fish, 새 사진·그림)를 원래대로 되돌림.
- 기존 `LakeTravelTest.RunBatch`(18항목)는 저장을 되돌리지 않음(다이어리 fish 스탬프, `fish.json`이 남음).

## 알아 둘 함정
- 배치 모드에선 `WaitForEndOfFrame`이 안 옴 → 코루틴이 멈춤. 프레임 대기는 `yield return null`.
- 배치 모드에서 가짜 `PointerUpEvent`가 전달되지 않음(누르기는 됨) → 테스트는 누르기만 실제 이벤트로 보내고 탭 열기·끌기 이동/놓기는 같은 함수를 리플렉션으로 부름. 진짜 마우스 조작은 사람이 확인해야 함.
- 배치 스크린샷은 화면 크기가 달라서 **월드 위에 띄우는 것(주황 마름모, 입질 "!")의 위치가 어긋나 보임**. 게임에선 같은 방식의 마름모가 정상이라 문제없을 것으로 보지만 "!"는 실제로 확인 못 함.
- Painter2D: `QuadraticCurveTo`로 만든 경로에 `ClosePath`를 쓰면 요소 모서리로 선이 튐(물감 덩어리에서 겪음). 원은 `MoveTo(시작점)` 후 `Arc`.
- Label에 `generateVisualContent`로 바탕을 그리면 글자 위에 그려짐 → 바깥 상자에 그리고 Label을 자식으로.
- Unity `Color`/`Color32`는 서로 암시 변환이 있어서 `new[] { (Color)a, color32 }` 같은 배열 추론이 모호해짐 → `new Color[] { ... }`.

## 아직 확인 못 한 것 / 다음 후보
- 에디터에서 진짜 마우스로: 다이어리 끌어다 붙이기, 이젤 그리기, 낚시 타이밍 손맛, 입질 "!" 위치, 낚시 카메라 확대 정도.
- 하단 상호작용 안내(타원 알약) 스타일 바꾸기.
- 글꼴: 아직 OS 맑은 고딕. 손글씨 계열(구글 Gaegu/Jua, OFL)로 바꾸면 스크랩북 느낌이 살 것.
- Lake 씬에 예전 필드 `biteWindow: 1`이 남아 있음(안 쓰임, 무해). 씬을 다시 저장하면 사라짐.
