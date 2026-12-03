# Amber Days

가을 숲속 작은 오두막에서 소녀와 고양이가 보내는 느긋한 하루를 담은 아늑한 생활 게임.
장작을 지펴 불을 피우고, 고구마를 굽고, 고양이를 돌보고, 호숫가에서 낚시를 하고, 하루의 끝을 다이어리에 꾸며 남깁니다.

> 소개 영상(약 6분, 자막): _링크를 여기에_

## 할 수 있는 것

| 구분 | 내용 |
|---|---|
| 오두막 생활 | 장작 넣기·불 피우기·불 쬐기, 커튼·책장, 의자·창가·침대에 앉고 눕기 |
| 요리 | 고구마·밤·마시멜로를 벽난로나 오븐에 굽기, 마당에서 딴 호박·버섯으로 냄비 수프 |
| 차 | 주전자로 차 끓이기, 머그에 담긴 코코아 마시기 |
| 고양이 | 쓰다듬기(골골), 간식 주기, 혼자 돌아다니고 자는 고양이 |
| 기록 | 사진 찍기(P), 이젤에서 그림 그리기, 다이어리 — 글쓰기 + 스티커·사진·그림을 끌어다 붙여 꾸미기, 날짜별 저장 |
| 호숫가 | 마당 끝 오솔길로 이동, 낚시 미니게임(입질 → 초록 칸 맞추기), 물고기 도감 |
| 꾸미기 | 가구 배치 모드, 하늘(기본·겨울·달밤·은하수)·땅(가을·눈) 테마, 옷장에서 평상복 ↔ 잠옷 |
| 소리 | 씬·밤낮별 배경음악, 벽난로·바람·물소리, 발소리(나무/풀) 등 효과음, 음악·효과음 크기 조절 |

## 조작

| 키 | 동작 |
|---|---|
| WASD | 이동 (Shift 달리기) |
| E | 가까운 대상과 상호작용 (화면의 E 표시) |
| Q | 들고 있는 것 내려놓기 |
| P | 사진 찍기 |
| 마우스 드래그 / 휠 | 시점 돌리기 / 확대·축소 |
| Esc | 열린 창 닫기 |

## 실행하기

- **Unity 6000.6.7f1** (URP). Unity Hub에서 이 폴더를 열고 `Assets/AmberDays/Scenes/Cottage.unity`에서 Play.
- 빌드 순서: `Cottage`(시작) → `Lake`. Windows 빌드는 `File > Build Profiles`에서 Windows로 빌드.
- 저장 데이터: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Amber Days` (다이어리·사진·그림·물고기 기록·가구 배치·옷)

## 폴더 구성

| 경로 | 내용 |
|---|---|
| `Assets/AmberDays/Scenes` | `Cottage`(오두막·마당), `Lake`(호숫가) |
| `Assets/AmberDays/Scripts` | `Core`(시간대·저장·소리·카메라), `Player`(캐릭터·옷), `Interaction`(상호작용), `Cat`, `World`, `UI`(UI Toolkit을 C#으로 구성), `Editor`(빌더·임포터·테스트) |
| `Assets/AmberDays/Resources` | 런타임에 불러오는 UI 그림(`UI/`), 소리(`Audio/`), 갈아입는 옷(`Characters/`), 글꼴 |
| `Assets/AmberDays/Art` | 캐릭터(AmberGirl·고양이) FBX·애니메이션, 가구·소품 모델 |
| `CharacterWork/` | 캐릭터 제작 파이프라인(Blender 5.2 스크립트, `scripts/`의 번호 순서), 원본 `.blend` |
| `Tools/` | UI 시트 분리(`UiSheet`, `DiarySheet`), 소리 검수·가공(`SoundCheck`), 타이틀 로고 |
| `Sound/` | 게임용 소리(`.ogg`)와 제작 목록 `SOUND_LIST.md` (원본 wav·mp3는 로컬 보관) |
| `Docs/` | 인수인계(`HANDOFF.md`), 모델 요청서 |

## 만든 방법

- **캐릭터**: 3D 생성 모델을 Blender 5.2 **스크립트 파이프라인**으로 다듬음 — 얼굴 손보기 → 뼈대·가중치 → 동작 43개(코드로 키프레임) → 검수 렌더 → Unity FBX. 사람 손으로 `.blend`를 고치지 않고 스크립트를 다시 돌려 만듦 (`CharacterWork/scripts`, 검수 기록 `CharacterWork/AmberGirl_작업검수보고서.md`).
- **옷(잠옷)**: T자세의 옷 모델을 캐릭터 뼈대에 맞춰 자세를 맞춘 뒤 가중치를 주고 원래 자세로 되돌림(`28_pajama.py`). 게임에서 같은 뼈대에 다시 묶어 갈아입음.
- **UI**: 한 장짜리 일러스트 시트를 요소별 투명 PNG로 분리(`Tools/*Sheet`, numpy) → UI Toolkit을 C# 코드로 배치. 다이어리·물고기 도감은 같은 수채화 책 틀을 공유.
- **소리**: AI 사운드 생성으로 만든 원본을 수치로 검수하고 가공(반복 이음새, 길이·페이드, 크기 맞춤) → Ogg Vorbis (`Tools/SoundCheck`).
- **확인**: 에디터 상단 메뉴 `Amber Days/디버그 창`에 빌드·점검 버튼이 모여 있음. UI 자동 점검 `DiaryUiTest`(실제 포인터 이벤트 + 스크린샷, 32항목).

## 사용한 도구

Unity 6 (URP, UI Toolkit, Input System) · Blender 5.2 (Python) · Tripo (3D 모델 생성) · VARCO Sound (음악·효과음 생성) · Claude Code (개발 보조)

글꼴: Jua, Gaegu (SIL Open Font License)
