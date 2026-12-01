# 대시 이펙트 PixelLab 원본 (2026-12-01, 임시 브랜치 tmp/dash-fx-raw)

원본 크기 그대로 저장했다. 리사이즈와 색 보정은 하지 않았다. 애니메이션의 frame_000은 입력 첫 프레임 그대로다.

## 크레딧 (구독 생성 횟수)
- 시작: 1724 남음
- 커밋 시점: 1681 남음 (43 사용). dash_burst 재시도(아래 anim_2) 6회분은 작업이 끝나면 추가로 빠진다. 예상 합계 49회, 상한 60회 이내.

## 스타일 기준
- `Assets/Art/Characters/StarChild/T1_64_40f/Idle/south.png` (80x80). 지시서의 `Idle/south_00.png`는 없어서 이 파일을 썼다.
- style_image는 캔버스보다 클 수 없어 리사이즈 없이 잘라 썼다: `_style_ref/starchild_idle_south_crop64.png` (x4,y6 64x64), `_style_ref/starchild_idle_south_crop32_head.png` (x21,y12 32x32).
- palette: `Docs/ArtStyle/starchild_48_palette.hex` 41색 전부 (palette_name "StarChild 41").

## 1) dash_burst (64x64)
- 도구: `create_image_pro_flash` (5회씩), 시드 101/202/303 → `cand_1`~`cand_3`
- 프롬프트: "pixel art VFX only, no character: small ring-shaped puff of indigo and violet stardust smoke kicked up from the ground at a dash start, seen from low top-down 3/4 view (flat ellipse on the ground), with a few tiny cyan and pale gold four-point star sparkles, dark navy selective outline, transparent background"
- 고른 것: **cand_2** (선명한 고리, 금색·하늘색 반짝이가 적당함)
- 애니메이션: `animate_image_pixminimax` 40프레임 (6회), 시드 7 → `anim_1` (41장)
  - 프롬프트: "the puff bursts outward along the ground, smoke curls and thins, sparkles twinkle and drift up, everything dissipates; last frames almost empty"
  - 결과: 0~6에서 한 번 사라졌다가 7~28에서 작은 고리부터 다시 퍼지고 29~37에서 흩어진다. 38~40은 빈 프레임.
  - **쓸 만한 구간: frame_007 ~ frame_037** (작은 고리 → 바깥으로 퍼짐 → 반짝이 올라감 → 흩어짐).
- 재시도 `anim_2` (시드 31, 6회): job `f9bc5cbc-a73a-4195-9810-add65244f48f`. 커밋 시점에 아직 생성 중이라 프레임을 못 받았다. 받는 법: `https://api.pixellab.ai/mcp/images/f9bc5cbc-a73a-4195-9810-add65244f48f/download?index=N` (N=0~40).
  - 프롬프트: "one continuous burst that never re-forms: the dust ring expands outward along the ground and grows wider, the smoke curls upward and gets thinner and more transparent, the tiny stars twinkle and float upward, then the smoke breaks apart into small wisps that fade away; the final frames are almost empty"

## 2) sparkle (32x32)
- 도구: `create_image_pro_flash` (5회씩)
  - 하늘색: "single small four-point star sparkle, sky cyan #92e8fa body with a white core, pixel art, crisp, transparent background, no outline glow blur", 시드 11/22
  - 금색: "single small four-point star sparkle, warm gold #f2d768 body with a pale bright core, pixel art, crisp, transparent background, no outline glow blur", 시드 33/44
- 고른 것: **sparkle_cyan/cand_2**, **sparkle_gold/cand_2** (작아서 번쩍일 때 커질 여유가 있음)
- 애니메이션: `animate_image_pixminimax` 16프레임 (각 1회), 시드 7 → `anim_1` (17장)
  - 프롬프트: "the star pops in, flashes bright, rotates slightly, shrinks and fades out to nothing"
  - 결과: 작아졌다가 → 다시 커지며 번쩍(하늘색 7, 금색 8) → 줄어들며 사라짐. 하늘색 15~16, 금색 16은 빈 프레임.

## 생성 횟수
| 항목 | 호출 | 생성 횟수 |
| --- | --- | --- |
| dash_burst 후보 | 3 | 15 |
| sparkle 후보 | 4 | 20 |
| dash_burst 애니메이션 | 2 (1회 재시도) | 12 |
| sparkle 애니메이션 | 2 | 2 |
| 합계 | 11 | 49 (재시도 포함 예상) |
