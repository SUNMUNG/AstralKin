# 핑 이펙트 그림 (TEMP, 2026-12-09)

마우스 휠 클릭 핑(`Assets/Scripts/Vfx/PingMarkers.cs`)이 쓰는 그림. PixelLab 이펙트 도구(vfx_workbench)로 만들었다.
공용 팔레트 색만 쓴다(2a2760·484a80·7073c7·92cbf6·e6ecf7·f6fdfd, 외곽선 010421). 반투명 픽셀 없음, `check_art.py vfx` 2개 통과.
밝은 은빛으로 그려서 코드에서 찍은 사람의 자리 색(P1 은백, P2 금, P3 연보라, P4 민트)을 곱해 칠한다.
PixelLab My effects에 "AstralKin ping_appear TEMP", "AstralKin ping_loop TEMP" 이름으로 원본이 있다 (슬라이더로 고칠 수 있다).

| 파일 (Resources/PingFx/) | 쓰는 곳 | 칸 | 장 | fps | 기준점 |
| --- | --- | --- | --- | --- | --- |
| `ping_appear.png` | 핑 나타나기 (한 번): 별이 떨어져 내려앉고 땅에 고리가 퍼진다 | 64×64 | 9 | 18 | (32,48) |
| `ping_loop.png` | 핑 떠 있기 (반복): 빛기둥 위에 별이 떠 흔들리고 땅에서 고리가 퍼진다 | 64×64 | 12 | 12 | (32,48) |

시트 순서: 왼쪽 위에서 오른쪽으로, 다음 줄. 기준점 = 핑을 찍은 땅 자리.
최종 그림이 정해지면 같은 이름·같은 칸 크기로 바꿔 끼우면 된다 (장 수가 바뀌면 `PingMarkers.Load`의 숫자도 바꾼다).
