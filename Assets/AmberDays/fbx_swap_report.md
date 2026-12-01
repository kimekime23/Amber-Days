# FBX 교체 리포트

- 생성: 2026-11-30 16:54
- 메뉴: `Amber Days/Swap Furniture To FBX` (되돌리기: `Amber Days/Revert Furniture To Placeholders`)
- 크기 표기: 가로X × 깊이Z × 높이Y (m). 크기 규칙 `native`(FBX 원래 크기 유지)

## 교체됨 (5)

- `armchair` ← `ornate_floral_armchair.fbx` · 회전 180° · 크기 0.827×0.815×1.05 m
- `bed` ← `classic_wooden_bed.fbx` · 회전 90° · 크기 1.913×1.58×1.099 m
- `logs` ← `wood_logs_stack.fbx` · 회전 0° · 크기 0.659×0.633×0.424 m
- `kitchen_counter` 화덕 ← `vintage_kitchen_stove.fbx` · 회전 180° · 크기 0.716×0.514×1.253 m · 뒷면을 벽에 붙임 · 주전자 → 스토브 윗면 0.591
- `mug_cocoa` ← `stylized_floral_mug.fbx` · 크기 0.125×0.095×0.104 m · 액체 원판 지름 0.071 높이 0.085

## 경고 (0)

- 없음

## 앵커·충돌 다시 계산 (10)

- `bed` 좌석 → FBX LieRoot (4.68, 3.5)
- `bed` 이불(Blanket) → BedBlanket 연결
- `bed` 눕는 높이 = LieRoot 0.551
- `bed` 일어서는 위치를 FBX 밖으로 밀어냄
- `armchair` 쿠션 윗면 0.478 → sitHeight 0.448
- 고양이 잠자리 `bed` 높이 0.574
- `armchair` 충돌 box 반폭 (0.48, 0.48) 중심 (0, 0) → box 반폭 (0.413, 0.352) 중심 (0, 0.06) (정점 단면 0.05~0.6 m)
- `bed` 충돌 box 반폭 (1.19, 0.83) 중심 (-0.04, 0) → box 반폭 (0.956, 0.79) 중심 (0, 0) (정점 단면 0.05~0.6 m)
- `logs` 충돌 circle r 0.36 중심 (0, 0) → circle r 0.318 중심 (0, 0) (정점 단면 0.05~0.6 m)
- 손으로 옮긴 가구 3개는 그 위치 유지(Assets/AmberDays/Data/manual_poses.json)

## 유지됨(임시 모델) (36)

- `rug` (큰 러그) — FBX 없음, 기존 유지
- `rugRound` (둥근 러그) — FBX 없음, 기존 유지
- `rugBed` (침대 옆 러그) — FBX 없음, 기존 유지
- `rugCat` (작은 러그) — FBX 없음, 기존 유지
- `sidetable` (작은 탁자) — 임시(지름 0.59)보다 큼(0.85). 충돌 원 반경 0.42로 다시 계산, 머그는 상판 윗면
- `table` (식탁) — 원형→직사각형(1.56×0.79). 충돌은 box. 의자 재배치 권장: chair1 Unity(0.9,0,0.6) rotY 0, chair2 Unity(0.9,0,2.1) rotY 180. 펜던트 조명은 식탁 위 2.7m 유지(또는 golden_chandelier 수정 후 교체)
- `chair1` (식탁 의자) — 의자 FBX가 한 종류라 3개 모두 같은 모델
- `chair2` (식탁 의자) — -
- `deskchair` (책상 의자) — 책상이 깊어져(0.905) 의자를 Unity z -3.55로 0.17 앞으로
- `night` (협탁) — 위에 baroque_table_lamp.fbx를 올려 램프 교체(아래 extra 참고), 조명 위치는 램프 갓 안
- `plant` (큰 화분) — 높이 1.25(임시 2.25보다 낮음). 규격상 1.25로 키워 텍스처 밀도 낮음
- `plant2` (화분) — -
- `catbed` (고양이 바구니) — FBX 없음
- `crate` (간식 상자) — FBX 없음(간식통만 교체)
- `cushion1` (방석) — -
- `cushion2` (방석) — -
- `easel` (이젤) — FBX 없음
- `stool` (물감 스툴) — 높이 0.45. 기존 물감 팔레트 소품은 위에 그대로 올림
- `lamp` (스탠드 조명) — 실내 스탠드 FBX 없음(vintage_street_lamp는 2.6m 가로등이라 바깥용)
- `trunk` (트렁크) — FBX 없음. 위에 book_stack_two.fbx 올리기(extra)
- `fireplace` (벽난로) — 로컬 Y -90°로 방 안(-X)을 보게. 폭 2.6이 기존 자리(2.1)보다 넓어 z -3.3~-0.7 차지, 장작 바구니와 0.05m 간격 → 바구니를 Unity z -0.2로. 높이 2.67이고 굴뚝부 없음 → 그 위 벽은 기존 돌 굴뚝 임시 모델 유지. 불꽃 위치는 화실 안쪽 중심에 다시 맞춤
- `window_seat` (창가 벤치) — FBX 없음(stone_garden_bench는 바깥용 돌 벤치)
- `desk` (작업 책상) — 폭 1.27(기존 1.83), 깊이 0.905. 뒷벽에 붙이고 다이어리·커피 머그·스탠드 위치를 상판 윗면에 다시 계산
- `bookshelf` (책장) — 꺼내 보는 책은 기존 별도 메시 유지
- `apple_crate` (사과 상자) — -
- `mug_tea` (차 머그) — 받침째 들어 마심. 액체 면은 별도 원판 메시로 추가(비우기/채우기)
- `mug_coffee` (커피 머그) — 액체 면 별도 메시
- `kettle` (주전자) — 노드가 1개라 spout 노드 없음 → 바운딩 박스에서 가장 먼 쪽 끝 위를 김 위치로
- `diary_book` (다이어리) — 닫힌 책. 표지 열기 이벤트(0.8초)에서 open_book_ginkgo.fbx로 메시 교체, 닫을 때 다시 교체(표지 회전 애니메이션 대신)
- `treat_jar` (간식통) — 뚜껑이 분리돼 있지 않음 → 뚜껑 들썩임 대신 통 전체가 통통 튀기
- `food_sweetpotato` (고구마(꼬치)) — -
- `food_chestnut` (밤(꼬치)) — -
- `food_marshmallow` (마시멜로(꼬치)) — -
- `log` (장작) — -
- `character` (플레이어 캐릭터) — 이번 묶음에 없음
- `cat` (고양이) — 이번 묶음에 없음

## 보류 — include=ask, 배치하지 않음 (23)

- `potted_rose.fbx` (장미 화분) — 제안 위치: 방 오른쪽 앞 빈 바닥 또는 창가. 화분 3개 중 남는 것
- `golden_fringe_table_lamp.fbx` (술 장식 램프) — 제안 위치: 작은 탁자 위. 
- `golden_chandelier.fbx` (샹들리에) — 제안 위치: 식탁 펜던트 대체. 규격 미완: 누워 있음 → 세우고 원점을 천장 고리로 옮긴 뒤 사용
- `golden_wall_sconce.fbx` (벽 등) — 제안 위치: 벽난로 양옆 벽. 규격 미완: 원점이 벽 부착면이 아님
- `rose_lantern.fbx` (장미 랜턴) — 제안 위치: 벽난로 선반 또는 창가. 규격 미완: 원점이 벽 부착면이 아님(바닥에 두면 그대로 사용 가능)
- `hanging_flower_basket.fbx` (걸이 화분) — 제안 위치: 서까래에 매달기. 
- `gilded_birdcage.fbx` (새장) — 제안 위치: 창가 벤치 끝 또는 트렁크 위. 
- `floral_jewelry_box.fbx` (보석함) — 제안 위치: 협탁 또는 책장 선반. 
- `rose_keepsake_box.fbx` (장미 상자) — 제안 위치: 책장 선반. 
- `ornate_grandfather_clock.fbx` (괘종시계) — 제안 위치: 새 가구: 둘 벽 자리가 없어 자리 정해야 함. 기존 벽시계와 중복
- `ornate_standing_mirror.fbx` (전신 거울) — 제안 위치: 새 가구: 자리 정해야 함. 
- `baroque_vanity_mirror.fbx` (화장대) — 제안 위치: 새 가구: 자리 정해야 함. 
- `baroque_wardrobe.fbx` (옷장) — 제안 위치: 새 가구: 1.63×1.44×2.2로 큼, 자리 정해야 함. 
- `ornate_curio_cabinet.fbx` (장식장) — 제안 위치: 새 가구: 자리 정해야 함. 
- `ornate_floral_loveseat.fbx` (2인 소파) — 제안 위치: 새 가구: 러그 앞 등 자리 정해야 함. 
- `stone_garden_bench.fbx` (돌 벤치) — 제안 위치: 바깥 앞마당. 바깥 정원용
- `stone_tiered_fountain.fbx` (분수) — 제안 위치: 바깥 앞마당. 바깥 정원용, 숲속 오두막 분위기와 맞는지 확인
- `iron_gate_leaf_left.fbx` (철문(왼쪽)) — 제안 위치: 바깥 앞마당 입구. 바깥용, 기둥과 세트
- `iron_gate_leaf_right.fbx` (철문(오른쪽)) — 제안 위치: 바깥 앞마당 입구. 
- `stone_gate_pillar_left.fbx` (문기둥(왼쪽)) — 제안 위치: 바깥 앞마당 입구. 
- `stone_gate_pillar_right.fbx` (문기둥(오른쪽)) — 제안 위치: 바깥 앞마당 입구. 
- `vintage_street_lamp.fbx` (가로등) — 제안 위치: 바깥 앞마당(밤에 켜짐). 바깥용 2.6m
- `flowering_pink_bush.fbx` (꽃 덤불) — 제안 위치: 바깥 정원. 바깥용

