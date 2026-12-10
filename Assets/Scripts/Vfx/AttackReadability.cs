using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// TEMP(시험): 공격 가시성 1~3번 (SH 12/10, 진단 페이지 https://claude.ai/artifact/DcTEFMLwgupRexGYQpTipJ 에서 '1~3번 먼저').
    /// 1) 기본 공격 이펙트를 진짜 판정 크기로: 1·2타 = 밤하늘 띠 (바깥 하늘색 테두리가 판정 끝, 테두리에 별자리 마디),
    ///    3타 = 별빛 찌르기 (창 끝 + 판정 끝 호). 예전 얇은 검 궤적 선은 그리지 않는다 (검 그림은 그대로).
    /// 2) 기본 공격 명중 = 맞은 적 위에 작은 베기 불꽃 (큰 하얀 별 대신, 적의 흰 번쩍임이 가려지지 않게).
    /// 3) 발밑 조준 바늘 + 별 커서 (AimMarker): 판정이 나가는 정확한 마우스 방향.
    /// 그림은 0 생성 (코드로 그린 픽셀 시트, Resources/StarChildAttackFx). 판정·데미지는 바꾸지 않는다.
    /// Enabled = false면 예전 모습 (실제 흐름 시험에서 O 키). 수치와 그림 모두 TEMP.
    /// </summary>
    public static class AttackReadability
    {
        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Enabled = true; }

        // 시트: 한 칸 176x176 (PixelLab 이펙트 도구로 그림), 몸 가운데(판정 기준점)가 칸 한가운데. 8장 24fps.
        // fx_nsw: 10줄 = 시계 방향 휘두르기 5줄(오른쪽, 22.5, 45, 67.5, 위) + 반시계 5줄. fx_nth: 찌르기 5줄. fx_ncut: 32x32 5장.
        // 다른 방향은 좌우·상하 뒤집기로 만든다 (뒤집으면 도는 방향도 바뀐다). 그림의 판정 원 반지름 51px = 1.6유닛, 부채꼴 110도.
        public const float DrawnRange = 1.6f;
        public const float Fps = 24f;
        const int Cell = 176, Frames = 8, Bases = 5;
        static Sprite[][] swing, thrust;
        static Sprite[] cut;
        static bool loaded;

        static bool Load()
        {
            if (loaded) return swing != null;
            loaded = true;
            var tsw = Resources.Load<Texture2D>("StarChildAttackFx/fx_nsw");
            var tth = Resources.Load<Texture2D>("StarChildAttackFx/fx_nth");
            var tcut = Resources.Load<Texture2D>("StarChildAttackFx/fx_ncut");
            if (tsw == null || tth == null || tcut == null) { Debug.LogWarning("[AttackReadability] 이펙트 시트를 찾지 못했다 (Resources/StarChildAttackFx)."); return false; }
            swing = Slice(tsw, 2 * Bases, Frames, Cell);
            thrust = Slice(tth, Bases, Frames, Cell);
            cut = Slice(tcut, 1, 5, 32)[0];
            return true;
        }

        static Sprite[][] Slice(Texture2D t, int rows, int cols, int cell)
        {
            t.filterMode = FilterMode.Point;
            var r = new Sprite[rows][];
            for (int y = 0; y < rows; y++)
            {
                r[y] = new Sprite[cols];
                for (int x = 0; x < cols; x++)
                    r[y][x] = Sprite.Create(t, new Rect(x * cell, t.height - (y + 1) * cell, cell, cell), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            }
            return r;
        }

        /// <summary>정확한 조준을 16방향으로 맞추고, 그릴 줄과 뒤집기를 정한다. clockwise = 화면에서 시계 방향으로 휘두르는가.</summary>
        static int Base(Vector2 aim, ref bool clockwise, out bool flipX, out bool flipY)
        {
            float th = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            int k = Mathf.RoundToInt(th / 22.5f);
            if (k <= -8) k += 16;           // -180 → 180
            flipX = flipY = false;
            if (k >= 0 && k <= 4) return k;
            if (k > 4) { flipX = true; clockwise = !clockwise; return 8 - k; }
            if (k >= -4) { flipY = true; clockwise = !clockwise; return -k; }
            flipX = flipY = true; return k + 8;
        }

        /// <summary>1·2타 휘두르기 그림. 없으면 null.</summary>
        public static Sprite[] Swing(Vector2 aim, bool clockwise, out bool flipX, out bool flipY)
        {
            flipX = flipY = false;
            if (!Load()) return null;
            int b = Base(aim, ref clockwise, out flipX, out flipY);
            return swing[(clockwise ? 0 : Bases) + b];
        }

        /// <summary>3타 찌르기 그림. 없으면 null.</summary>
        public static Sprite[] Thrust(Vector2 aim, out bool flipX, out bool flipY)
        {
            flipX = flipY = false;
            if (!Load()) return null;
            bool cw = true;
            return thrust[Base(aim, ref cw, out flipX, out flipY)];
        }

        /// <summary>작은 베기 불꽃 (왼쪽 아래 → 오른쪽 위). 없으면 null.</summary>
        public static Sprite[] Cut => Load() ? cut : null;
    }
}
