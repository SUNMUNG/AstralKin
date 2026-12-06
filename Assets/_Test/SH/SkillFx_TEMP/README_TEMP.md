# SkillFx_TEMP (별의 아이 Q·R·쓰러짐 이펙트, TEMP)

SH 시험 씬(`Assets/_Test/SH/Step4/RunTest_TEMP.unity`)에서만 쓰는 임시 이펙트입니다. 최종 그림이 오면 이 폴더째 지웁니다.

## 스크립트

- `StarChildSkillFx_TEMP.cs`: Q 초승달 검기 그림, R 검기 강화(시전, 오라, 검기, 명중). 내 캐릭터에만 붙습니다.
- `StarChildDownFx_TEMP.cs`: 쓰러짐 '별 남기기'와 부활 연출 (12/5 확정 시안 A의 계산을 옮김).

## 그림 (`Resources/SkillFx_TEMP/`)

| 파일 | 칸 크기, 장 수 | 무엇 |
| --- | --- | --- |
| `fx_qwave_a0/a22/a45/a67_TEMP.png` | 120x120, 8장 (15fps) | Q 검기. 0·22.5·45·67.5도 그림을 90도씩 돌려 16방향으로 씀 |
| `fx_rwave_a0/a22/a45/a67_TEMP.png` | 96x96, 8장 (15fps) | R 강화 중 기본 공격의 검기 |
| `fx_rhit_TEMP.png` | 56x51, 8장 (16fps) | 검기 명중 |
| `fx_rcast_back/front_TEMP.png` | 116x131, 14장 (20fps) | R 시전 (몸 뒤, 몸 앞) |
| `fx_raura_back/front_TEMP.png` | 68x103, 12장 (12fps) | R 강화 중 오라 (몸 뒤, 몸 앞) |
| `fx_eheal_back/front_TEMP.png` | 73x91, 14장 (20fps) | E 회복 (몸 뒤: 빛기둥과 발밑 고리, 몸 앞: 올라가는 고리와 별가루). PixelLab My effects "AstralKin E heal TEMP". 뒤 시트의 빛기둥은 인게임에서 어두운 비석처럼 보여서, 남색 외곽선 없이 위가 열린 빛줄기 묶음으로 다시 찍었다 (스크립트로 고침) |
| `fx_rcast_body_se_TEMP.png` | 96x112, 10장 (0.04초씩) | R 시전 몸 그림, 남동쪽 (남서는 뒤집음). 별의 검과 번쩍임을 구워 넣음 |
| `fx_down_se_TEMP.png` | 80x80, 3장 | 쓰러질 때 무너지는 몸 그림, 남동쪽 |

## 출처

- 검기, 명중, 시전, 오라: PixelLab 이펙트 도구(vfx_workbench)로 만든 그림. 생성 횟수는 쓰지 않았습니다. 색은 공용 팔레트 41색에 맞췄습니다.
- R 시전 몸 그림, 무너지는 몸 그림: 목업을 만들 때 PixelLab으로 만든 별의 아이 맨손 프레임.
- 모두 TEMP 그림이고 최종 그림이 필요합니다.
