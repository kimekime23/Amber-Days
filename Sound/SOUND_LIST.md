# Amber Days 사운드 제작 목록

아늑한 가을 오두막 생활 게임(SD 캐릭터, 수채화풍)의 배경음악과 효과음이다.
VARCO Sound(https://sound.varco.ai, MCP: `https://sound.varco.ai/api/mcp`)로 아래 목록을 만든다.
만든 파일은 이 폴더(`Amber Days/Sound/`)에 **표의 파일 이름 그대로** 넣는다. Unity 연결은 따로 한다.

## 공통 규격

- 형식: `.ogg` (안 되면 `.wav`), 44.1 kHz, 스테레오(효과음은 모노도 됨)
- 분위기: 따뜻하고 잔잔하다. 갑작스럽게 크거나 날카로운 소리는 피한다.
- 음량: 배경음악은 -16 LUFS 안팎, 효과음은 피크 -3 dB 안쪽
- 반복 재생용(loop)은 끝과 처음이 끊김 없이 이어져야 한다. 앞뒤 무음과 페이드는 넣지 않는다.
- 한 항목에 후보가 여러 개 나오면 `_a`, `_b`를 붙여 같이 넣는다. 예: `bgm_cottage_a.ogg`

## 배경음악 (1~2분, 반복 재생)

| 파일 이름 | 쓰는 곳 | 만들 때 넣을 설명 |
|---|---|---|
| `bgm_cottage` | 오두막(기본 씬) | Cozy autumn cottage, acoustic guitar and music box, slow and warm, gentle and relaxing, seamless loop, 70 BPM |
| `bgm_lake` | 호숫가 씬 | Calm lakeside afternoon, soft piano and light strings, peaceful, airy, gentle water feeling, seamless loop, 72 BPM |
| `bgm_night` (선택) | 밤 시간대 | Quiet night lullaby, music box and soft pad, very slow and sleepy, seamless loop, 60 BPM |

## 짧은 효과음 (1초 안팎, 반복 재생 아님)

| 파일 이름 | 쓰는 곳 | 만들 때 넣을 설명 |
|---|---|---|
| `sfx_title` | 게임 시작 로고 | Soft magical chime sparkle, single gentle shimmer, warm, 1.5 seconds |
| `sfx_step_wood` | 집 안 걷기 | Light footstep on wooden floor, small child, soft slipper, single step |
| `sfx_step_grass` | 마당 걷기 | Light footstep on dry autumn grass and leaves, soft, single step |
| `sfx_pickup` | 물건 집기 | Soft cute pop, picking up a small object, gentle |
| `sfx_putdown` | 물건 내려놓기 | Soft wooden tap, placing a small object down |
| `sfx_splash` | 낚시찌 던지기 | Small fishing bobber landing in calm water, light splash |
| `sfx_bite` | 낚시 입질 | Quick bubbly plop with tiny ripple, fish biting |
| `sfx_catch` | 물고기 낚음 | Happy short jingle, cute success sound, 1.5 seconds |
| `sfx_cat` | 고양이 | Small cute kitten meow, soft and short |
| `sfx_cat_purr` | 고양이 쓰다듬기 | Gentle cat purring, 2 seconds |
| `sfx_page` | 다이어리 펼치기·넘기기 | Paper page turning, soft notebook |
| `sfx_cloth` | 옷 갈아입기 | Soft fabric rustle with a tiny sparkle |
| `sfx_match` | 불 붙이기 | Match strike and small flame ignite |
| `sfx_wood_drop` | 장작 넣기 | Wooden log placed into fireplace, soft thud |
| `sfx_ui_click` | 버튼 누르기 | Soft wooden UI click, cute, very short |
| `sfx_sticker` | 다이어리 스티커 붙이기 | Soft sticker peel and press, cute |

## 반복 재생 환경음 (3~10초)

| 파일 이름 | 쓰는 곳 | 만들 때 넣을 설명 |
|---|---|---|
| `amb_fire` | 벽난로 근처 | Crackling fireplace, cozy, soft wood crackle, seamless loop |
| `amb_kettle` (선택) | 주전자 끓을 때 | Kettle gently boiling and whistling softly, loop |
| `amb_lake` (선택) | 호숫가 | Calm lake water lapping, soft breeze, distant birds, seamless loop |
| `amb_wind` (선택) | 마당 | Gentle autumn breeze with rustling leaves, seamless loop |

## 우선순위

1. `bgm_cottage`, `bgm_lake`, `sfx_title`
2. `sfx_step_wood`, `sfx_step_grass`, `amb_fire`
3. 나머지

1번만 있어도 먼저 연결할 수 있다.

## 정리 결과 (2026-12-02)

게임에서 쓰는 파일은 이 폴더 바로 아래의 `.ogg`다. `Tools/SoundCheck/process.py`로 다시 만들 수 있다(수치 확인은 `check.py`).

- `_original/`: VARCO에서 받은 원본(48 kHz wav). 배경음악 원본 mp3와 1차 가공본은 `_prev/`에 있다.
- 배경음악: 앞뒤 페이드와 무음을 걷어내고, 끝 4초를 처음과 섞어 끊김 없이 반복된다. 길이 2분 40초~3분 20초, RMS -18 dBFS
- 효과음: 소리가 잦아드는 곳 또는 종류별 최대 길이에서 짧게 페이드하며 잘랐다(0.15~2.5초). 앞뒤 3 ms 이상 페이드로 '틱' 소리를 없앴다. 들리는 크기는 종류별로 맞췄다.
- 발소리: 한 걸음씩 잘라 `sfx_step_wood_1~6`, `sfx_step_grass_1~3`로 나눴다(재생할 때 무작위로 고름).
- 환경음 루프: 이음새는 원래대로 두고 크기만 맞췄다. 주전자 a·c도 이제 b와 같은 크기다.
- 후보(a/b)는 둘 다 남겨 두었다. 들어 보고 하나씩 고르면 된다.
