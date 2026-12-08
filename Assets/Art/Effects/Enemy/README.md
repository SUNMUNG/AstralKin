# 몹 공통 이펙트 (2026-12-08)

모든 적에게 공통으로 나오는 맞는 이펙트와 죽는 이펙트입니다. `Assets/Scripts/Vfx/EnemyHitFx.cs`가 게임 시작 때 저절로 생겨서 `Enemy.AnyDamaged`, `Enemy.AnyDeathShown`을 듣고 재생합니다 (모든 PC).
예전 무료 이펙트(`fx_hit_spark_*`, `fx_explosion_*`, PR #101에서 지움) 자리를 채웁니다.

| 파일 | 칸 크기, 장 수 | 무엇 |
| --- | --- | --- |
| `Resources/EnemyFx/fx_enemy_hit.png` | 29x33, 5장 (16fps) | 맞을 때: 보라·흰 네 갈래 별과 별가루 (후보 H1). 별 가운데 = 칸의 (13.5, 16.5) |
| `Resources/EnemyFx/fx_enemy_death.png` | 80x80, 9장 (16fps) | 죽을 때: 성운 구름 펑과 금빛 별 (후보 D2). 구름 가운데 = 칸의 (40.5, 40.5) |

- 맞을 때: 적의 `HitPoint`에 1~2픽셀 흔들어서 냅니다. 같은 적에게 0.08초에 한 번까지. 보스는 1.5배.
- 캐릭터 전용 명중 그림(별의아이 기본 공격·강공격·검기 명중)이 같은 자리에 나오면 `EnemyHitFx.Claim()`으로 알려서 공통 스파크는 쉽니다. 나중에 캐릭터 전용 명중을 더 만들면 같은 줄을 넣으면 됩니다.
- 죽을 때: 몸이 0.12초 흰 실루엣(`AstralKin/RollFxFill` 셰이더)으로 번쩍이고 그 자리에서 성운 펑이 재생됩니다. 엘리트 1.5배, 보스 2배.
- 보관 후보 (사용자 12/8): H2 금빛 펀치 플래시 = 나중에 마법 공격 계열 명중, H3 별가루 베임 = 나중에 레이피어 연격 명중. 시안 페이지 https://claude.ai/artifact/TFgB3DK1EuetewuaZ1GkJF

## 출처

PixelLab 이펙트 도구(vfx_workbench)로 만든 그림 (생성 횟수 0). PixelLab "My effects"에 "AstralKin mob hit H1 violet star TEMP", "AstralKin mob death D2 nebula poof"로 저장되어 있어 슬라이더로 다시 고칠 수 있습니다. 색은 공용 팔레트 41색 안, 외곽선 `#010421`, 반투명 픽셀 없음. `check_art.py vfx` 통과.
