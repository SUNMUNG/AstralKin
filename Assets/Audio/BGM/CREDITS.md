# 배경 음악 출처

- 만든 사람: NK (노국)
- 만든 곳: Suno (https://suno.com), 유료 플랜(Pro/Premier)으로 만들었다 (12/9 NK 확인).
- 권리: Suno 약관상 유료 구독 중에 만든 곡은 만든 사람이 주인이고 상업적으로 쓸 수 있다. 구독을 끊어도 그대로다.
  - https://help.suno.com/en/articles/2416769 (Does Suno own the music I make?)
  - https://help.suno.com/en/articles/13614785 (유료 구독자가 내려받은 곡은 상업 이용 가능)
- 무료 플랜으로 만든 곡은 상업적으로 쓸 수 없으니 이 폴더에 넣지 않는다.
- 넣은 날: 2026-12-09

## 곡과 쓰는 곳

파일은 `Resources/Bgm/` 안에 있고, 어디서 트는지는 `Assets/Scripts/Sound/Music.cs`가 정한다 (TEMP: 기획서에 없어서 임시로 정했다).

| 파일 | 원래 이름 | 트는 곳 |
| --- | --- | --- |
| bgm_title | 타이틀화면 | 타이틀 씬 |
| bgm_hub | 마을 | 마을(판 밖), 결과 화면 |
| bgm_map1 ~ bgm_map5 | 1맵 기본 ~ 5맵 기본 | 1~5맵, 그 맵을 깬 뒤의 대기방 |
| bgm_map1_boss ~ bgm_map5_boss | 1맵 보스 ~ 5맵 보스 | 그 맵 보스 방에서 싸우는 동안 |
| bgm_map6 | 6맵 기본 | 블랙홀 |
| bgm_map6_boss | 6맵 보스 | 블랙홀 보스 방에서 싸우는 동안 |

곡을 바꾸려면 같은 이름의 파일로 덮어쓴다 (.meta는 그대로 둔다).
