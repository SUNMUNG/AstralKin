# 별의 아이 이펙트 (1단 확정, 2026-12-07)

플레이어 프리팹 `Assets/Prefabs/Player/StarChild_Melee.prefab`의 `StarChildKit`이 `Assets/Art/Characters/StarChild/StarChild_Art.asset`을 통해 이 폴더의 시트를 씁니다.
시트는 Read/Write가 켜져 있어야 합니다 (별자리 검 판에 찍거나 색을 바꿀 때 픽셀을 읽습니다).

## 스크립트 (`Assets/Scripts/Player/StarChild/`, `Assets/Scripts/Vfx/`)

- `StarChildKit.cs`: 프리팹에 붙어 아래 컴포넌트를 연결하고, 진화 형태의 이펙트 색을 바꾸고, HUD 스킬 아이콘을 넣습니다.
- `StarChildSwordFx.cs` (+ `StarSwordCanvas.cs`, `StarSwordData.cs`): 기본 공격 1·2·3타, 강공격, E 회복의 별자리 검과 궤적.
- `StarChildSkillFx.cs`: Q 초승달 검기, R 검기 강화(시전, 오라, 검기, 명중), E 회복 그림.
- `StarChildDownFx.cs`: 쓰러짐 '별 남기기'와 부활 연출 (모든 캐릭터 공통 연출이라 색을 바꾸지 않음).
- `Vfx/RollFx.cs` (+ `Vfx/Shaders/RollFxFill.shader`): 구르기 별가루와 무적 테두리.
- `Vfx/FxRecolor.cs`: 진화 형태의 이펙트 색 바꾸기.

## 그림

| 파일 | 칸 크기, 장 수 | 무엇 |
| --- | --- | --- |
| `fx_qwave_a0/a22/a45/a67.png` | 120x120, 8장 (15fps) | Q 검기. 0·22.5·45·67.5도 그림을 90도씩 돌려 16방향으로 씀 |
| `fx_rwave_a0/a22/a45/a67.png` | 96x96, 8장 (15fps) | R 강화 중 기본 공격의 검기 |
| `fx_rhit.png` | 56x51, 8장 (16fps) | 검기 명중 |
| `fx_rcast_back/front.png` | 116x131, 14장 (20fps) | R 시전 (몸 뒤, 몸 앞) |
| `fx_raura_back/front.png` | 68x103, 12장 (12fps) | R 강화 중 오라 (몸 뒤, 몸 앞) |
| `fx_eheal_back/front.png` | 73x91, 14장 (20fps) | E 회복 (몸 뒤: 빛줄기와 발밑 고리, 몸 앞: 올라가는 고리와 별가루) |
| `fx_rcast_body_se.png` | 96x112, 10장 (0.04초씩) | R 시전 몸 그림, 남동쪽 (남서는 뒤집음). 몸이라 이펙트 색을 바꾸지 않음 |
| `fx_down_se.png` | 80x80, 3장 | 쓰러질 때 무너지는 몸 그림, 남동쪽 |
| `fx_sl_*.png`, `fx_ss_*.png` | 176x160 | 강공격 베기 (다 모음 / 덜 모음), 5방향 |
| `fx_charge.png` | 86x85 | 강공격 모으기 |
| `fx_tw.png` | 68x103 | 반짝임 |
| `fx_hit.png`, `fx_hit_basic.png` | 104x97, 68x51 | 강공격·기본 공격 명중 |

## 진화 형태의 이펙트 색

`CharacterForm.effectRamp`(어두운 색 → 밝은 색 7개)가 있으면, 이펙트의 푸른 계열 점(색상 150~320도, 채도 0.15 이상)을 밝기 순서대로 그 색으로 바꿉니다. 흰색·금색 반짝임은 그대로입니다.
기획서 진화 표 '모션·이펙트 메모' 기준: 샛별 검사 남색, 행성 기사 보라, 은하 기사 자두색·연보라. 큰별 검사 갈래(붉은거성·푸른거성)는 기획서에 색이 없어서 비워 두었습니다 (1단 색).
미리보기: `python _tools~/recolor_preview.py Assets/Art/Effects/StarChild out.png`

## 출처

- 검기, 명중, 시전, 오라, 베기, 모으기: PixelLab 이펙트 도구(vfx_workbench)로 만든 그림. 색은 공용 팔레트 41색에 맞췄습니다.
- R 시전 몸 그림, 무너지는 몸 그림: PixelLab으로 만든 별의 아이 맨손 프레임.
- `_tools~/export_unity_TEMP.py`는 예전 시험 폴더(`Assets/_Test/SH/StarSword_TEMP`) 기준으로 `StarSwordData`와 프레임 에셋을 만들던 도구입니다. 다시 쓰려면 경로와 이름(`_TEMP`)을 지금 폴더에 맞춰야 합니다.
