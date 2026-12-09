using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 분위기 조명 (SH 12/8, '중간 세기'로 확인받음): 맵을 그 맵 색으로 살짝 어둡게 깔고, 빛나는 소품 둘레만 그 빛 색으로 밝힌다.
    /// - 맵 바닥·벽·소품(DungeonSkin, RoomDressing이 만드는 그림)에만 MoodLit 재질을 입힌다.
    ///   캐릭터, 적, 투사체, 예고 표시, 문, 떠다니는 입자는 이 재질을 쓰지 않아서 원래 밝기 그대로다 (플레이에 방해되지 않게).
    /// - URP Light2D를 쓰지 않는다. 빛 목록을 셰이더 전역 값으로 직접 넘긴다 (화면에 걸치는 빛 최대 24개, 플레이어 둘레 빛 포함).
    /// - 테마별 바탕 밝기·빛 색은 DungeonTheme의 '분위기 조명' 값, 소품별 빛은 DressingItem의 light 값.
    /// - Strength를 0으로 두면 꺼진다 (옵션 화면에는 아직 연결하지 않았다).
    /// 셰이더를 못 찾으면(빌드에서 빠짐 등) 재질을 주지 않아서 조명 없이 예전처럼 보인다.
    /// </summary>
    [DefaultExecutionOrder(200)] // 카메라(RoomCamera 100)가 자리를 잡은 뒤에 빛을 고른다
    public class MoodLighting : MonoBehaviour
    {
        public const int MaxLights = 24; // MoodLit.shader의 AK_MOOD_MAX와 같아야 한다

        /// <summary>조명 세기. 0 = 끔(원래 화면), 1 = 켬.</summary>
        public static float Strength = 1f;

        /// <summary>옵션 '효과 > 타격 빛' (12/9). 끄면 Flash가 아무것도 하지 않는다. '번쩍임 줄이기'도 막는다.</summary>
        public static bool HitLightOption = true;

        /// <summary>밝기 합의 위쪽 한계 기본값 (원래 밝기의 배수). 빛이 겹쳐도 이 위로는 안 밝아져서 눈이 부시지 않다.</summary>
        public const float DefaultCap = 1.28f;
        /// <summary>지금 쓰는 밝기 한계. 마을(HubMoodLighting)처럼 분위기를 세게 까는 곳만 잠깐 바꾸고, 떠날 때 DefaultCap으로 되돌린다.</summary>
        public static float Cap = DefaultCap;
        /// <summary>빛 둘레에 색을 더하는 양. 던전은 0(곱하기만), 마을만 켠다.</summary>
        public static float AddGlow = 0f;
        /// <summary>플레이어 둘레를 고르게 밝히는 약한 빛: 어두운 구석에서도 내 주변은 읽히게.</summary>
        static readonly Vector3 PlayerLight = new Vector3(0.25f, 0.25f, 0.28f);
        const float PlayerLightRadius = 4.7f;
        /// <summary>빛이 아주 천천히 숨쉬는 폭 (±5%).</summary>
        const float Breath = 0.05f;
        /// <summary>잠깐 번쩍이는 빛(타격 빛 등)을 동시에 몇 개까지 둘지. 넘치면 가장 오래된 것을 지운다.</summary>
        public const int MaxFlashes = 4;

        struct FlashLight
        {
            public Vector2 at;
            public Vector3 color;
            public float radius, start, duration;
        }

        static readonly List<FlashLight> flashes = new List<FlashLight>();

        static readonly int AmbientId = Shader.PropertyToID("_Ambient");
        static readonly int EmisLoId = Shader.PropertyToID("_EmisLo");
        static readonly int EmisHiId = Shader.PropertyToID("_EmisHi");
        static readonly int EmisSatId = Shader.PropertyToID("_EmisSat");
        static readonly int CellId = Shader.PropertyToID("_Cell");
        static readonly int PosId = Shader.PropertyToID("_AKMoodPos");
        static readonly int ColId = Shader.PropertyToID("_AKMoodCol");
        static readonly int CountId = Shader.PropertyToID("_AKMoodCount");
        static readonly int StrengthId = Shader.PropertyToID("_AKMoodStrength");
        static readonly int CapId = Shader.PropertyToID("_AKMoodCap");
        static readonly int AddId = Shader.PropertyToID("_AKMoodAdd");

        class ThemeMaterials
        {
            public Material tiles, props;
        }

        static readonly Dictionary<DungeonTheme, ThemeMaterials> materials = new Dictionary<DungeonTheme, ThemeMaterials>();
        static Shader shader;
        static bool shaderLooked;
        static MoodLighting runner;

        readonly Vector4[] pos = new Vector4[MaxLights];
        readonly Vector4[] col = new Vector4[MaxLights];
        readonly float[] score = new float[MaxLights];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            materials.Clear();
            shader = null;
            shaderLooked = false;
            runner = null;
            Cap = DefaultCap;
            AddGlow = 0f;
            flashes.Clear();
            MoodLight.Active.Clear();
            Shader.SetGlobalFloat(StrengthId, 0f);
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>이 테마의 맵 그림에 입힐 재질. tileSheet = 32픽셀 칸 타일 시트(바닥·벽·바닥 무늬)인지. 조명을 안 쓰면 null (기본 재질 그대로 두면 된다).</summary>
        public static Material MaterialFor(DungeonTheme theme, bool tileSheet)
        {
            if (theme == null || !theme.moodLighting) return null;
            if (!shaderLooked)
            {
                shaderLooked = true;
                shader = Resources.Load<Shader>("MoodLighting/MoodLit");
                if (shader == null) Debug.LogWarning("[MoodLighting] MoodLit 셰이더를 못 찾았다. 분위기 조명 없이 그린다.");
            }
            if (shader == null) return null;
            EnsureRunner();
            if (!materials.TryGetValue(theme, out var m) || m.tiles == null || m.props == null)
            {
                m = new ThemeMaterials
                {
                    tiles = new Material(shader) { name = "MoodLit Tiles (" + theme.name + ")" },
                    props = new Material(shader) { name = "MoodLit Props (" + theme.name + ")" },
                };
                m.tiles.SetFloat(CellId, Room.PixelsPerUnit);
                m.props.SetFloat(CellId, 0f);
                materials[theme] = m;
                Apply(theme, m);
            }
            return tileSheet ? m.tiles : m.props;
        }

        /// <summary>소품 자리에 빛을 하나 붙인다. light의 rgb = 색, a = 세기. 테마의 빛 색(moodLightTint)을 곱한다.</summary>
        public static MoodLight AddLight(Transform parent, Vector3 localPosition, DungeonTheme theme, Color light, float radius)
        {
            if (theme == null || !theme.moodLighting || light.a <= 0f || radius <= 0f) return null;
            var go = new GameObject("MoodLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var l = go.AddComponent<MoodLight>();
            Color tint = theme.moodLightTint;
            l.color = new Vector3(light.r * tint.r, light.g * tint.g, light.b * tint.b) * light.a;
            l.radius = radius;
            return l;
        }

        /// <summary>
        /// at에 잠깐 번쩍이는 빛을 둔다 (SH 12/9 "화면 생동감" 3번 타격 빛). color = sRGB 배수(바탕 밝기에 더해진다), duration초 동안 줄어든다.
        /// 맵 바닥·벽·소품(MoodLit)만 밝아지고 캐릭터·적은 원래 밝기 그대로다. 각자 화면에서만 보인다.
        /// </summary>
        public static void Flash(Vector2 at, Vector3 color, float radius, float duration)
        {
            if (Strength <= 0f || radius <= 0f || duration <= 0f) return;
            if (!HitLightOption || AstralKin.Vfx.ScreenJuice.ReduceFlashing) return;
            if (flashes.Count >= MaxFlashes) flashes.RemoveAt(0);
            flashes.Add(new FlashLight { at = at, color = color, radius = radius, start = Time.time, duration = duration });
        }

        static void EnsureRunner()
        {
            if (runner != null) return;
            var go = new GameObject("MoodLighting (runtime)");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<MoodLighting>();
        }

        static void Apply(DungeonTheme theme, ThemeMaterials m)
        {
            Apply(theme, m.tiles);
            Apply(theme, m.props);
        }

        static void Apply(DungeonTheme theme, Material mat)
        {
            // Color를 Vector로 넣어서 색 공간 변환 없이 숫자 그대로 넘긴다 (셰이더가 sRGB 배수로 계산한다)
            mat.SetVector(AmbientId, (Vector4)theme.moodAmbient);
            mat.SetFloat(EmisLoId, theme.moodEmissive.x);
            mat.SetFloat(EmisHiId, Mathf.Max(theme.moodEmissive.x + 0.01f, theme.moodEmissive.y));
            mat.SetFloat(EmisSatId, theme.moodEmissiveSaturation);
        }

        void OnDestroy()
        {
            if (runner == this) runner = null;
            Shader.SetGlobalFloat(StrengthId, 0f);
        }

        void LateUpdate()
        {
#if UNITY_EDITOR
            // 에디터에서 테마 값을 고치면 바로 보이게
            foreach (var kv in materials)
                if (kv.Key != null && kv.Value.tiles != null && kv.Value.props != null) Apply(kv.Key, kv.Value);
#endif
            int count = 0;
            var cam = UnityEngine.Camera.main;
            if (cam != null && Strength > 0f)
            {
                Vector2 c = cam.transform.position;
                float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;

                // 플레이어 둘레 빛이 먼저 (항상 들어간다)
                var players = PlayerNetwork.All;
                for (int i = 0; i < players.Count && count < MaxLights; i++)
                {
                    var p = players[i];
                    if (p == null || !p.isActiveAndEnabled) continue;
                    Vector2 at = (Vector2)p.transform.position + new Vector2(0f, 0.4f);
                    if (Mathf.Abs(at.x - c.x) > halfW + PlayerLightRadius || Mathf.Abs(at.y - c.y) > halfH + PlayerLightRadius) continue;
                    pos[count] = new Vector4(at.x, at.y, 1f, 1f / PlayerLightRadius);
                    col[count] = new Vector4(PlayerLight.x, PlayerLight.y, PlayerLight.z, 0f);
                    score[count] = float.NegativeInfinity;
                    count++;
                }

                // 잠깐 번쩍이는 빛 (타격 빛): 플레이어 빛 다음, 소품 빛보다 먼저 (항상 들어간다)
                float time = Time.time;
                for (int i = flashes.Count - 1; i >= 0; i--)
                {
                    var f = flashes[i];
                    float k = 1f - (time - f.start) / f.duration;
                    if (k <= 0f) { flashes.RemoveAt(i); continue; }
                    if (count >= MaxLights) continue;
                    if (Mathf.Abs(f.at.x - c.x) > halfW + f.radius || Mathf.Abs(f.at.y - c.y) > halfH + f.radius) continue;
                    k *= k; // 처음에 세고 빨리 줄어든다
                    pos[count] = new Vector4(f.at.x, f.at.y, 0.6f, 1f / f.radius);
                    col[count] = new Vector4(f.color.x * k, f.color.y * k, f.color.z * k, 1f);
                    score[count] = float.NegativeInfinity;
                    count++;
                }

                // 화면에 걸치는 소품 빛 중 화면 가운데에 가까운 것부터
                var lights = MoodLight.Active;
                for (int i = 0; i < lights.Count; i++)
                {
                    var l = lights[i];
                    if (l == null || l.radius <= 0f) continue;
                    Vector2 at = l.transform.position;
                    float dx = Mathf.Abs(at.x - c.x), dy = Mathf.Abs(at.y - c.y);
                    if (dx > halfW + l.radius || dy > halfH + l.radius) continue;
                    float s = Mathf.Sqrt(dx * dx + dy * dy) - l.radius;
                    int slot;
                    if (count < MaxLights) slot = count++;
                    else
                    {
                        // 꽉 찼으면 가장 먼 빛과 바꾼다
                        slot = -1;
                        float worst = s;
                        for (int k = 0; k < MaxLights; k++)
                            if (score[k] > worst) { worst = score[k]; slot = k; }
                        if (slot < 0) continue;
                    }
                    float breath = 1f + Breath * Mathf.Sin(time * 1.6f + l.Phase);
                    pos[slot] = new Vector4(at.x, at.y, Mathf.Max(0.05f, l.height), 1f / l.radius);
                    col[slot] = new Vector4(l.color.x * breath, l.color.y * breath, l.color.z * breath, l.bump ? 1f : 0f);
                    score[slot] = s;
                }
            }
            for (int k = count; k < MaxLights; k++)
            {
                pos[k] = Vector4.zero;
                col[k] = Vector4.zero;
            }
            Shader.SetGlobalVectorArray(PosId, pos);
            Shader.SetGlobalVectorArray(ColId, col);
            Shader.SetGlobalFloat(CountId, count);
            Shader.SetGlobalFloat(CapId, Cap);
            Shader.SetGlobalFloat(AddId, Mathf.Max(0f, AddGlow));
            Shader.SetGlobalFloat(StrengthId, Mathf.Clamp01(Strength));
        }
    }
}
