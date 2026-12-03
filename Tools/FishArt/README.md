# 물고기 도감 수채화 그림

- `blender -b --factory-startup -P paint.py` (Blender 5.2 내장 파이썬 + numpy, PNG 쓰기는 `../DiarySheet/common.py`)
- 결과 `out/`: `fish_0~3.png`(피라미·붕어·송어·잉어, 300×144, 왼쪽을 봄, 투명), `photo_water.png`(폴라로이드 창 201×160 비율, 402×320)
- 물속 배경은 `Resources/UI/FishCodex`의 수초·물방울 그림을 붙여 씀.
- `out/`의 그림을 `Assets/AmberDays/Resources/UI/Fish/`에 복사(메타는 Common/panel_large와 같은 설정).
- Unity: `FishArt.Make(index, …)`가 PNG를 먼저 쓰고 없으면 painter2D 그림. `FishDexPanel`의 사진 창 배경은 `photo_water`.
