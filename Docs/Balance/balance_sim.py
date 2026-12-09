"""밸런스 계산기 (12/9 "수치 밸런스 다시 맞추기"에서 쓴 간단한 계산 모형).

게임을 돌리지 않고, 맵별 배율을 바꾸면 전투 방·엘리트·보스 시간과 받는 피해가 어떻게 달라지는지 표로 본다.
실제 플레이를 대신하지는 못한다. 값은 사람이 한 판 기록(RunLogs 12/8~12/9, runlog_summary.py)으로 맞춘 어림값이다.

    python Docs/Balance/balance_sim.py

기준으로 삼은 기록 (승천 0):
- 혼자 1맵: 전투 방의 적 체력 합 214~450 (평균 약 300), 방 11~36초, DPS 10~32, 방당 받은 피해 0~54.
  엘리트 방 10~13초. 보스(체력 1,800) 69초.
- 둘이서: 맵 평균 팀 DPS 1맵 46~56 → 2맵 121~151 → 3맵 202~223 (약 2.7배, 4.2배).
  2~3맵 전투 방 4~14초, 엘리트 4~9초, 보스 11~21초, 3맵에서 받은 피해는 맵 전체에 28.

모형:
- 플레이어 세기 P(맵) = 형태 배율 × 아이템·시너지 배율. '센 빌드'는 위 둘이서 한 기록에서 나온 값, '보통 빌드'는 그 75%.
- 방 시간 = 적 체력 합 / (기준 DPS × P). 기준 DPS는 혼자 1맵 기록에 맞췄다 (전투 방 12.3, 보스 20: 피하느라 못 때리는 시간 포함).
- 받는 피해 = 초당 1.5 × 맵 피해 배율 × (1 - 방어) × (방 시간 - 5초). 적이 다가와 예고하는 처음 몇 초는 맞지 않는다.
"""

MAPS = ["1맵", "2맵", "3맵", "4맵", "5맵", "블랙홀"]

BEFORE = dict(
    floor_health=[1, 1.8, 2.9, 4, 5.2, 6],
    floor_damage=[1, 1.3, 1.7, 2.1, 2.5, 2.8],
    boss_scale=[1.8, 1.6, 1.45, 1.25, 1.1, 1],
    elite_scale=2.0,
    party_health=[1, 1.6, 2.2, 2.8],
    party_boss=[1, 1.6, 2.2, 2.8],
    party_count=[1, 1.3, 1.6, 1.9],
    starlight=dict(map=10, boss=10, first=30, blackhole=50),
)
AFTER = dict(
    floor_health=[1, 2.3, 3.8, 5.2, 6.6, 7.6],
    floor_damage=[1, 1.3, 1.7, 2.1, 2.5, 2.8],
    boss_scale=[1.8, 1.7, 1.55, 1.35, 1.2, 1],
    elite_scale=3.5,
    party_health=[1, 1.6, 2.2, 2.8],
    party_boss=[1, 1.9, 2.8, 3.7],
    party_count=[1, 1.3, 1.6, 1.9],
    starlight=dict(map=15, boss=15, first=30, blackhole=50),
)

# 1맵 기준 값 (EnemyConfig, 방 프리팹의 웨이브)
ROOM_HP = 300.0          # 전투 방 하나의 적 체력 합 (혼자)
ELITE_HP = 150.0         # 별사슴 엘리트 기본 체력
ELITE_ADDS_HP = 36.0     # 같이 나오는 그림자 나방 3마리
BOSS_BASE_HP = [950, 1000, 1150, 1300, 1450, 2600]  # 맵별 보스 후보의 평균 기본 체력

# 플레이어 세기 (센 빌드). 형태: 1맵은 1단→2단, 2맵은 2단→3단, 그 뒤 3단.
FORM = [1.25, 1.55, 1.8, 1.8, 1.8, 1.8]
ITEMS = [1.1, 2.4, 3.2, 3.8, 4.4, 4.8]      # 아이템·줄기 스탯·시너지 (3맵까지는 기록, 그 뒤는 궤도가 다 찬 뒤의 교체 성장 어림)
BOSS_BONUS = 1.1                              # 보스는 맵 끝이라 맵 평균보다 조금 세다
MAX_HP = [110, 135, 155, 170, 185, 195]       # 형태·아이템으로 느는 최대 체력 어림
DEFENSE = [0.05, 0.2, 0.3, 0.35, 0.4, 0.4]    # 받는 피해 감소 어림 (상한 50%)

ROOM_DPS = 12.3   # 세기 1일 때 전투 방 실효 DPS (혼자 1맵 평균 17 / 1.38)
BOSS_DPS = 20.0   # 세기 1일 때 보스전 실효 DPS (혼자 1맵 보스 26~46)
HIT_RATE = 1.5    # 1맵에서 싸우는 동안 초당 받는 피해
SAFE_SECONDS = 5  # 방마다 맞지 않는 처음 몇 초


def times(cfg, build, players):
    rows = []
    n = players - 1
    for m in range(6):
        p_room = FORM[m] * ITEMS[m] * build
        p_boss = p_room * BOSS_BONUS
        pool = cfg["party_health"][n] * cfg["party_count"][n]
        room = ROOM_HP * cfg["floor_health"][m] * pool / (ROOM_DPS * p_room * players)
        elite_hp = (ELITE_HP * cfg["elite_scale"] * cfg["party_boss"][n] + ELITE_ADDS_HP * pool) * cfg["floor_health"][m]
        elite = elite_hp / (ROOM_DPS * 1.3 * p_room * players)  # 한 마리만 때려서 방보다 실효 DPS가 조금 높다
        boss_hp = BOSS_BASE_HP[m] * cfg["floor_health"][m] * cfg["boss_scale"][m] * cfg["party_boss"][n]
        boss = boss_hp / (BOSS_DPS * p_boss * players)
        taken = HIT_RATE * cfg["floor_damage"][m] * (1 - DEFENSE[m]) * max(0.0, room - SAFE_SECONDS)
        rows.append((room, elite, boss, boss_hp, 100 * taken / MAX_HP[m]))
    return rows


def show(title, build, players):
    print(f"\n== {title} ==")
    print(f"{'':6} | {'전투 방(초)':>16} | {'엘리트(초)':>16} | {'보스(초)':>16} | {'보스 체력':>16} | {'방당 피해(체력%)':>18}")
    b, a = times(BEFORE, build, players), times(AFTER, build, players)
    for m in range(6):
        cells = [f"{b[m][i]:6.0f} → {a[m][i]:<6.0f}" for i in range(5)]
        print(f"{MAPS[m]:6} | " + " | ".join(f"{c:>16}" for c in cells))


def starlight():
    tree_total, map_unlocks, first_kills = 8495 - 730, 450, 16 * 30  # 고르기 짝은 한쪽만 사는 것으로 셈
    print("\n== 별빛 (영구 재화) ==")
    for name, cfg in (("전", BEFORE), ("후", AFTER)):
        s = cfg["starlight"]
        three = 3 * (s["map"] + s["boss"])
        six = 6 * (s["map"] + s["boss"]) + s["blackhole"]
        need = tree_total + map_unlocks - first_kills
        print(f"{name}: 3맵까지 깬 판 {three}, 블랙홀까지 깬 판 {six} (별빛 수액 4단이면 x1.2). "
              f"나무+맵 해금 {tree_total + map_unlocks} 중 첫 처치 보너스 {first_kills}을 빼고 다 채우려면 끝까지 깬 판 약 {need / six:.0f}판")


if __name__ == "__main__":
    show("혼자, 보통 빌드", 0.75, 1)
    show("혼자, 센 빌드", 1.0, 1)
    show("둘이서, 센 빌드 (기록과 같은 조건)", 1.0, 2)
    show("넷이서, 보통 빌드", 0.75, 4)
    starlight()
