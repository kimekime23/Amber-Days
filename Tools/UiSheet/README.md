# 신규 UI 시트 분리 (시험 적용)

- `source_sheet.webp`: 받은 원본 시트(1536×1024, 투명 배경)
- 순서(Blender 5.2 내장 파이썬, numpy):
  1. `blender -b --factory-startup -P load.py` → sheet.npy / sheet.png
  2. `python cut.py` → raw/ (요소별 자르기, 가장 큰 덩어리만)
  3. `python process.py` → final/ (버튼 글자 지우기, 아이콘 없는 버튼, 빈 원형 바탕, 가장자리 정리) + slices.json
- 결과는 `Assets/AmberDays/Resources/UI/Common/`에 복사. 9-slice 값은 `Scripts/UI/NewUi.cs`의 Slices 표.
- 게임에선 디버그 창 "UI 스타일"로 신규/예전을 바꿈(예전 코드·에셋은 그대로).
