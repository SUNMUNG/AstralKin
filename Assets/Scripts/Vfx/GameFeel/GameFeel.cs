using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 손맛·생동감 묶음 (SH 12/10 "소리 빼고 다 적용"): 화면에 보여 주기만 하는 효과들의 켜고 끄는 값.
    /// 1 몹 피격 반응, 2 방의 마지막 적 마무리 연출, 3 3타·치명타 강조, 4 캐릭터 찌그러짐·달릴 때 기울기, 5 발 먼지,
    /// 6 몹 공격 예고 강조, 7 방향 있는 화면 밀림, 8 적 등장 연출, 9 재화 튀어나오기, 10 조준 쪽을 조금 더 보여 주는 카메라,
    /// 11 체력바 흰 덩어리·체력 낮을 때 화면 가장자리, 12 지나가면 흔들리는 풀·베면 부서지는 소품, 13 작은 생물.
    /// 전부 각자 화면에서만 돌고 판정·수치는 바꾸지 않는다 (예외: 등장 연출 동안 몹이 가만히 있는 것, 3타·치명타의 멈춤 시간).
    /// Enabled를 끄면 전부 이 묶음이 들어오기 전 화면으로 돌아간다 (PlayKit_TEMP의 O 키). 수치는 모두 TEMP(미정이라 임시값).
    /// </summary>
    public static class GameFeel
    {
        public static bool Enabled = true;

        // 하나씩 끄고 켜며 볼 수 있게 열어 둔 값 (기본 전부 켬)
        public static bool MobHurt = true, KillFinisher = true, HitTiers = true, PlayerSquash = true, StepDust = true,
            Telegraph = true, Kick = true, SpawnIntro = true, CoinPop = true, LookAhead = true, HealthJuice = true,
            Props = true, Critters = true;

        public static bool On(bool feature) => Enabled && feature;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Enabled = true;
            MobHurt = KillFinisher = HitTiers = PlayerSquash = StepDust = Telegraph = Kick = SpawnIntro = CoinPop = LookAhead = HealthJuice = Props = Critters = true;
            MeleeHit = null;
        }

        /// <summary>내 근접 공격이 맞았을 때의 정보 (이 PC에서만).</summary>
        public struct MeleeHitInfo
        {
            /// <summary>때린 사람의 몸 자리, 조준 방향.</summary>
            public Vector2 Origin, Aim;
            /// <summary>맞은 대상 중 첫 번째 (불꽃을 낼 자리).</summary>
            public Component First;
            public int Count;
            /// <summary>기본 공격이면 true (Step = 1~3타). 강공격·돌진 등은 false.</summary>
            public bool Basic;
            public int Step;
            public bool Crit;
        }

        /// <summary>내 근접 공격이 하나 이상 맞았을 때 (PlayerCombat이 알린다).</summary>
        public static event Action<MeleeHitInfo> MeleeHit;

        public static void RaiseMeleeHit(in MeleeHitInfo info)
        {
            if (Enabled) MeleeHit?.Invoke(info);
        }

        /// <summary>
        /// 3번: 타마다 멈춤 시간을 다르게 한다. 기본 공격 1타는 조금 짧게, 2타는 그대로, 3타는 길게, 치명타는 더 길게.
        /// TEMP: 0.085초를 넘기지 않는다 (0.09초부터는 PlayerCombat이 강공격처럼 화면을 크게 흔든다). 치명타만 0.12초까지.
        /// </summary>
        public static float TierHitStop(float seconds, bool basic, int step, bool crit)
        {
            if (!On(HitTiers) || seconds <= 0f) return seconds;
            float s = seconds;
            if (basic)
            {
                if (step == 1) s = seconds * 0.8f;
                else if (step == 3) s = Mathf.Max(seconds, Mathf.Min(seconds * 1.7f, 0.085f));
            }
            if (crit) s = Mathf.Min(s + 0.035f, Mathf.Max(s, 0.12f));
            return s;
        }
    }

    /// <summary>
    /// 손맛 묶음 이펙트 그림 (Assets/Art/Effects/Feel/Resources/FeelFx). 가로로 한 줄에 칸이 이어진 그림을 칸마다 잘라 준다.
    /// 그림은 12/10에 기존 이펙트(몹 피격·죽음, 아이템 고리)와 같은 팔레트·같은 방식으로 만들었다.
    /// </summary>
    public static class FeelFxArt
    {
        public const float PPU = 32f;

        public struct Strip
        {
            public string File;
            public int W, H, Frames;
            /// <summary>기준점 (칸 왼쪽 위에서 잰 픽셀). 발이 닿는 자리.</summary>
            public float Ax, Ay;
            public float Fps;

            public Strip(string file, int w, int h, int frames, float ax, float ay, float fps)
            {
                File = file; W = w; H = h; Frames = frames; Ax = ax; Ay = ay; Fps = fps;
            }

            public float Length => Frames / Fps;
        }

        /// <summary>걸음 먼지: 발이 땅에 닿을 때마다 작은 뭉게 먼지.</summary>
        public static readonly Strip StepDust = new Strip("fx_step_dust", 16, 12, 6, 8f, 11f, 16f);
        /// <summary>미끄러짐 먼지: 멈추거나 방향을 확 바꿀 때 가던 쪽(오른쪽 기준 그림)으로 쓸리는 먼지.</summary>
        public static readonly Strip SkidDust = new Strip("fx_skid_dust", 30, 16, 7, 6f, 15f, 16f);
        /// <summary>적 등장, 바닥 장: 어두운 틈이 열리고 경고색 테두리가 퍼진다.</summary>
        public static readonly Strip SpawnGround = new Strip("fx_spawn_ground", 50, 24, 12, 25f, 12f, 16f);
        /// <summary>적 등장, 위 장: 빛기둥이 내려오고 보라 연기가 터진다. 바닥 장과 같이 시작한다.</summary>
        public static readonly Strip SpawnAir = new Strip("fx_spawn_air", 37, 63, 13, 18f, 45f, 16f);
        /// <summary>등장 그림에서 연기가 터지는 장이 시작하는 때 (초). 이때 몹이 보이기 시작한다.</summary>
        public const float SpawnRevealTime = 8f / 16f - 0.02f;

        static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            cache.Clear();
            missing.Clear();
        }

        /// <summary>칸마다 자른 그림. 파일이 없으면 null (그 효과는 그림 없이 쉰다).</summary>
        public static Sprite[] Frames(Strip s)
        {
            if (cache.TryGetValue(s.File, out var got)) return got;
            if (missing.Contains(s.File)) return null;
            var tex = Resources.Load<Texture2D>("FeelFx/" + s.File);
            if (tex == null || tex.width < s.W * s.Frames || tex.height < s.H)
            {
                missing.Add(s.File);
                Debug.LogWarning("[FeelFxArt] 그림을 못 찾았거나 크기가 다릅니다: FeelFx/" + s.File);
                return null;
            }
            var frames = new Sprite[s.Frames];
            var pivot = new Vector2(s.Ax / s.W, 1f - s.Ay / s.H);
            for (int f = 0; f < s.Frames; f++)
            {
                frames[f] = Sprite.Create(tex, new Rect(f * s.W, tex.height - s.H, s.W, s.H), pivot, PPU, 0, SpriteMeshType.FullRect);
                frames[f].name = s.File + "_" + f;
            }
            cache[s.File] = frames;
            return frames;
        }

        /// <summary>한 번 재생하고 사라진다. 자리는 그림 픽셀에 맞춘다. 그림이 없으면 null.</summary>
        public static AstralKin.Combat.SheetFx Play(Strip s, Vector2 at, int sortingLayerId, int sortingOrder, bool flipX = false)
        {
            var frames = Frames(s);
            if (frames == null) return null;
            at = new Vector2(Mathf.Round(at.x * PPU) / PPU, Mathf.Round(at.y * PPU) / PPU);
            var fx = AstralKin.Combat.SheetFx.Create(frames, s.Fps, false, at, 1f, Color.white, sortingOrder);
            fx.Renderer.sortingLayerID = sortingLayerId;
            fx.Renderer.flipX = flipX;
            return fx;
        }
    }
}
