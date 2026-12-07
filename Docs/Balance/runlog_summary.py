"""판별 기록(RunLogs) 요약 도구.

게임이 persistentDataPath/RunLogs/ 에 남긴 all_rooms.csv, all_floors.csv, all_runs.csv 를 읽어
판마다, 맵마다 핵심 숫자를 표로 보여 준다.

    python Docs/Balance/runlog_summary.py <RunLogs 폴더>
    (Windows 기본 위치: %USERPROFILE%\\AppData\\LocalLow\\<회사>\\<제품>\\RunLogs)

옵션: --run <판 번호 앞부분> 으로 한 판만, --asc <단계> 로 승천 단계만.
"""
import argparse
import csv
import os
import statistics
from collections import defaultdict


def read(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def num(row, key):
    try:
        return float(row.get(key) or 0)
    except ValueError:
        return 0.0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    ap.add_argument("--run", default="")
    ap.add_argument("--asc", type=int, default=None)
    a = ap.parse_args()

    runs = read(os.path.join(a.folder, "all_runs.csv"))
    rooms = read(os.path.join(a.folder, "all_rooms.csv"))
    floors = read(os.path.join(a.folder, "all_floors.csv"))

    def keep(r):
        if a.run and not r["run"].startswith(a.run):
            return False
        if a.asc is not None and int(num(r, "ascension")) != a.asc:
            return False
        return True

    runs, rooms, floors = [r for r in runs if keep(r)], [r for r in rooms if keep(r)], [r for r in floors if keep(r)]

    print(f"판 {len(runs)}개")
    for r in runs:
        print(f"  {r['run']} 승천 {r['ascension']} 인원 {r['players']}: {r['result']}, {r['last_floor']}맵, "
              f"{float(r['time_s']) / 60:.1f}분, 쓰러짐 {r['downs']}, 받은 피해 {r['taken']}, 남은 재화 {r['coins_end']}, {r['form']} {r['synergy']}")

    print("\n맵 x 방 종류 평균 (싸움이 있던 방)")
    print("맵  종류      방수  싸움초  받은피해  맞은수  팀DPS  가장아픈적")
    g = defaultdict(list)
    for r in rooms:
        if num(r, "fight_s") > 0:
            g[(int(num(r, "floor")), r["type"])].append(r)
    for (fl, ty), rs in sorted(g.items()):
        src = defaultdict(float)
        for r in rs:
            if r["top_source"]:
                src[r["top_source"]] += num(r, "top_source_dmg")
        top = max(src, key=src.get) if src else "-"
        m = lambda k: statistics.mean(num(r, k) for r in rs)
        print(f"{fl:<3} {ty:<9} {len(rs):>4} {m('fight_s'):>7.1f} {m('taken'):>9.1f} {m('hits'):>7.1f} {m('team_dps'):>6.1f}  {top}")

    print("\n맵별 평균")
    print("맵  판수  맵초  받은피해  쓰러짐  재화+  재화-  보스초  보스체력")
    gf = defaultdict(list)
    for r in floors:
        gf[int(num(r, "floor"))].append(r)
    for fl, rs in sorted(gf.items()):
        m = lambda k: statistics.mean(num(r, k) for r in rs)
        boss = [num(r, "boss_s") for r in rs if num(r, "boss_s") > 0]
        print(f"{fl:<3} {len(rs):>4} {m('time_s'):>5.0f} {m('taken'):>9.0f} {m('downs'):>6.1f} {m('coins_in'):>6.0f} {m('coins_out'):>6.0f} "
              f"{(statistics.mean(boss) if boss else 0):>7.1f} {m('boss_hp'):>8.0f}")


if __name__ == "__main__":
    main()
