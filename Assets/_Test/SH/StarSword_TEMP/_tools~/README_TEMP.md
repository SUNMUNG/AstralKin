# 별의 아이 별자리 검 이펙트 (기본 공격 1·2·3타, 강공격) — TEMP

2026-12-06에 SH가 웹 목업으로 1차 확정한 모습을 게임에 옮긴 것이다. 그림과 수치는 모두 임시다.
`_tools~` 폴더는 이름이 `~`로 끝나서 Unity가 가져오지 않는다.

## 무엇이 어디에 있나

| 파일 | 내용 |
| --- | --- |
| `StarChildSwordFx_TEMP.cs` | 내 플레이어에 붙는 컴포넌트. 공격하는 동안 몸 그림을 맨손 공격 그림으로 바꾸고 이펙트를 그린다 |
| `StarSwordCanvas_TEMP.cs` | 몸 앞뒤에 겹치는 256×256 픽셀 판. 별자리 검, 궤적, 별 잇기를 코드로 찍는다 |
| `StarSwordData_TEMP.cs` | 자동 생성. 방향·장마다 잰 주먹 위치와 검 각도 (손으로 고치지 않는다) |
| `Resources/StarSword_TEMP/Frames_*.asset` | 몸 그림 목록 (CharacterAnimSet 형식, 1·2·3타와 강공격) |
| `Resources/StarSword_TEMP/fx_*.png` | 강공격 이펙트 시트: 베기(방향별 큰 것 `sl`, 작은 것 `ss`), 모으기, 명중, 다 모았을 때 반짝임. Read/Write 켬 |
| `../EmptyHand_TEMP/Attack/Hit3` | 3타 몸 그림. 그림에 박혀 있던 흰 선 검을 지웠고, 정면(south)은 주먹이 커지지 않는 새 그림이다 |
| `../EmptyHand_TEMP/Heavy` | 강공격 몸 그림 (팔 당기기, 휘두른 뒤 2장. E·NE·N은 당기기 그림이 없다) |

연결은 `Step4/RunTest_TEMP.cs`의 `ApplyFormArt_TEMP`에서 한다. 맨손 별의 아이(1단)인 내 플레이어에만 붙는다.

## 동작 (모두 임시값, 기획서에 없음)

- 1장 = 0.04초. 1타 7장, 2타 6장 + 쉬는 박자 1장, 3타 13장 (모으기 4, 찌르기 2, 터짐 3, 마무리 2, 별가루 2).
- 타마다 길이가 달라서, 이 컴포넌트가 내 플레이어의 수치 복사본에서 `attackInterval`과 `attackHitDelay`를 타마다 바꾼다. 원본 수치 에셋은 그대로다.
- 마지막 공격 뒤 0.8초가 지나면 1타부터 다시 시작한다.
- 검은 대기 자세에서는 없고, 팔을 당기는 그림에서 생긴다. 1·2타가 맞으면 맞은 자리에 별을 남기고 3타가 그 별과 칼끝을 이어 터뜨린다.
- 강공격: 모으는 동안은 검 없이 손에 별빛만 모인다. 놓는 순간 검(시안 4번 '마디 검')이 번쩍이며 생기고 벤다. 절반 이상 모으면 큰 베기 그림, 다 모으면 검이 빛난다.
- 판정, 데미지, 입력은 `PlayerCombat` 그대로다.

## PlayerCombat에 더한 것

- `IsCharging`: 강공격을 모으는 중인지.
- `HideLocalSlashVfx`: 켜면 내 화면에서 기본 베기 이펙트(SlashVfx)를 그리지 않는다. 다른 PC로 가는 신호는 그대로다.
- `MeleeHitLanded`: 근접 타격이 맞았을 때 위치를 알려 준다.

## 알려진 한계

- 내 캐릭터에만 보인다. 다른 사람 화면에는 예전 그림과 예전 베기 이펙트가 보인다.
- 모으면서 걸을 때 손의 별빛은 대기 그림의 손 자리에 그대로 있다.
- 3타 찌르기는 E·NE 방향에 준비 그림이 약하고, 서쪽 세 방향은 뒤집은 그림이다.
- 콤보를 `PlayerCombat`에 정식으로 넣고 원격 플레이어에도 보이게 하는 일이 남았다.

## 다시 만들기

`export_unity_TEMP.py`가 목업 자료(프로젝트 파일 `anim-test/attack/starsword_v1`, `anim-test/heavy/mock_v2_8dir`)에서 그림, 목록 에셋, `.meta`, `StarSwordData_TEMP.cs`를 만든다. 경로는 클라우드 작업 폴더 기준이라 그대로는 돌지 않는다.

## 12/6 타격 이펙트 조절 (TEMP)

- 사용자 의견: 기본 공격은 타격 이펙트와 흔들림이 부족하고, 강공격은 타격 이펙트가 과하다.
- `fx_hit_TEMP.png` (강공격 명중, 104x97 칸 8장, 칸 배치는 그대로): 큰 번쩍임 원반·광선·고리를 빼고 0.7배로 줄임. PixelLab My effects "AstralKin heavy hit v2 TEMP" (예전 것은 "AstralKin heavy hit TEMP"로 남아 있음).
- `fx_hit_basic_TEMP.png` (기본 공격 명중, 68x51 칸 6장, 3칸 x 2줄, 기준점 (33,23)): 위 그림의 0.92배 크기에 불꽃 수를 줄인 것 (처음엔 0.62배였는데 게임에서 잘 안 보여 키움). My effects "AstralKin basic hit TEMP".
- 둘 다 PixelLab 이펙트 도구(vfx_workbench)로 만들었고 생성 횟수는 쓰지 않았다. 색은 공용 팔레트에 맞췄다.
