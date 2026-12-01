# 다이어리·물고기 도감 수채화 시트 분리

- `source_sheet.webp`: 받은 원본 시트(1536×1024, 투명 배경)
- 순서(Blender 5.2 내장 파이썬, numpy만):
  1. `blender -b --factory-startup -P load.py` → sheet.npy
  2. `python cut.py` → final/ 요소 23개(+ 검수용 contact.png)
  3. `python process.py` → final/ 파생 그림: 빈 탭 4개(`tab_*_blank`), 세로 서랍 판(`panel_label_tall`), 창 뚫린 사진 틀(`photo_frame_open`)
  - `python view.py 2 이름 이름…` → view.png(체커보드 확대 검수), `python measure.py` → 창·종이 안쪽 치수
- 결과는 `Assets/AmberDays/Resources/UI/Journal/`에 복사(메타는 Common과 같은 설정: 밉맵 없음, 알파 투명).
- Unity: `Scripts/UI/JournalBook.cs`(공용 책 틀) → `DiaryPanel`·`FishDexPanel`이 NewUi.On일 때 사용. 끄면(디버그 창 "UI 스타일") 예전 모양.
- 예전 에셋·스크립트 백업: `CharacterWork/backup_ui_journal_20261201/`
