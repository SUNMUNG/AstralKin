using System.Collections.Generic;
using AstralKin.Meta;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 화면 후처리와 캐릭터 주변광 (SH 12/9 "조명이나 셰이더 같은 부가 효과가 없어서 밋밋하다").
    /// 1) 후처리: 블룸(빛나는 픽셀 번짐), 비네트(화면 가장자리 살짝 어둡게), 색감(대비·채도 조금). 마을은 조금 세게, 던전은 약하게.
    ///    URP 기본 볼륨 설정은 세기가 전부 0이고 카메라 후처리도 꺼져 있었다. 여기서 전역 볼륨을 만들고 카메라 후처리를 켠다.
    /// 2) 캐릭터 주변광: 바닥·소품은 MoodLit 재질로 조명을 받지만 캐릭터·적(Sprite-Lit-Default)은 원래 밝기라 붙여 놓은 듯 떠 보였다.
    ///    URP 2D 전역 빛을 조금 밤색으로 물들이고(0.86 아래로는 안 내려감), 가까운 분위기 조명(MoodLight) 자리에 약한 Light2D를 둬서
    ///    등불 옆을 지나면 따뜻한 빛을 받게 한다. 바닥·소품(MoodLit)은 Light2D를 안 받으므로 두 번 밝아지지 않는다.
    /// 수치는 모두 TEMP. Strength를 0으로 두면 둘 다 꺼진다 (옵션 '효과 > 후처리 효과', 12/9).
    /// 4) 옵션 (12/9): 빛 번짐 배수, 비네트 켜기/끄기, 밝기(노출), 색약 보정(채널 믹서). 밝기·색약 보정은 후처리를 꺼도 적용된다.
    /// 3) 발광 부분만 블룸 (SH 12/9 "화면 생동감" 2번, ScreenJuice.Enabled일 때): 블룸 기준을 밝기 1 위로 올리고,
    ///    맵의 발광 픽셀(_AKMoodGlow → MoodLit)과 이펙트의 밝은 심(_AKFxGlow → FxGlow)만 1보다 밝게 내게 한다.
    ///    흰 머리처럼 원래 밝은 그림은 1을 넘지 않아 번지지 않는다. 꺼져 있으면 예전 값(밝기 0.65 기준)으로 돌아간다.
    /// </summary>
    [DefaultExecutionOrder(210)] // MoodLighting(200) 뒤
    public class PostFx : MonoBehaviour
    {
        /// <summary>0 = 끔 (예전 화면), 1 = 켬. 옵션 '효과 > 후처리 효과'가 바꾼다.</summary>
        public static float Strength = 1f;

        // ---- 옵션 (12/9 옵션 화면, GameSettings가 넣는다. 각자 화면에서만 적용된다) ----
        /// <summary>빛 번짐(블룸) 세기 배수. 0 = 블룸 끔, 1 = 원래 세기.</summary>
        public static float BloomOption = 1f;
        /// <summary>화면 가장자리 어둡게(비네트).</summary>
        public static bool VignetteOption = true;
        /// <summary>
        /// 위험 표시 (0~1, GameFeel 11번): 체력이 낮을 때 HUD(HudFeel)가 매 프레임 넣는다. 화면 가장자리가 그만큼 붉어진다.
        /// 옵션에서 비네트를 꺼도 이것은 보인다 (상태를 알려 주는 표시라서). TEMP.
        /// </summary>
        public static float Danger
        {
            get => dangerValue;
            set { dangerValue = value; dangerFrame = Time.frameCount; }
        }
        static float dangerValue;
        static int dangerFrame = -100;
        static readonly Color VignetteColor = new Color(0.01f, 0.01f, 0.06f), DangerColor = new Color(0.62f, 0.04f, 0.09f);
        const float DangerVignette = 0.38f; // 12/10 PC 확인: 0.2는 거의 안 보였다
        /// <summary>밝기 (노출, EV). 0 = 원래 밝기. 옵션 슬라이더 50%가 0이다.</summary>
        public static float BrightnessEv = 0f;
        /// <summary>색약 보정 필터 (끔 / 적색약 / 녹색약 / 청색약).</summary>
        public enum ColorFilter { None, Protan, Deutan, Tritan }
        public static ColorFilter ColorFilterOption = ColorFilter.None;
        /// <summary>번쩍임 줄이기(접근성)일 때 블룸에 곱하는 값. TEMP.</summary>
        public const float ReducedFlashBloom = 0.5f;

        // 색약 보정 행렬 (Machado 2009 색각 이상 흉내 + Fidaner 오차 옮기기, 행 = 출력 R/G/B, 값 = 퍼센트).
        // 구분이 어려운 색 차이를 다른 채널로 옮겨서 구분되게 한다. 흰색·회색은 그대로다 (행 합 = 100). TEMP: 세기 조절 없음.
        static readonly int[][,] FilterMatrix =
        {
            null,
            new int[,] { { 100, 0, 0 }, { 48, 48, 4 }, { 60, -69, 109 } },
            new int[,] { { 144, -63, 19 }, { 0, 100, 0 }, { -18, 19, 100 } },
            new int[,] { { 74, -41, 67 }, { 8, 59, 34 }, { 0, 0, 100 } },
        };

        struct Preset
        {
            public float bloomIntensity, bloomThreshold, bloomScatter, vignette, contrast, saturation;
            public Color ambient;      // 캐릭터가 받는 전역 빛 색 (1 = 원래 밝기)
            public float lightShare;   // 분위기 조명 세기를 캐릭터 빛으로 옮기는 비율
            public float moodGlow;     // 맵 발광 픽셀을 1보다 밝게 내는 양 (MoodLit _AKMoodGlow)
            public float fxGlow;       // 이펙트 밝은 심을 1보다 밝게 내는 양 (FxGlow _AKFxGlow)
        }

        // TEMP 값 (미리보기 /mnt/project-files/hub-redraw/post/ 로 고름)
        static readonly Preset Hub = new Preset
        {
            bloomIntensity = 1.2f, bloomThreshold = 0.65f, bloomScatter = 0.66f, vignette = 0.16f, contrast = 3f, saturation = 6f,
            ambient = new Color(0.86f, 0.88f, 1f), lightShare = 0.7f,
        };
        static readonly Preset Dungeon = new Preset
        {
            bloomIntensity = 0.85f, bloomThreshold = 0.68f, bloomScatter = 0.62f, vignette = 0.12f, contrast = 3f, saturation = 4f,
            ambient = new Color(0.93f, 0.94f, 1f), lightShare = 0.7f,
        };

        // 12/9 SH "공격 이펙트가 눈 아픈 부분이 있다" → 이펙트 발광 1.0 → 0.5.
        // 12/9 PC 화면 점검: 등불·분수 빛무리가 예전(밝기 0.65 기준)보다 약해짐(분수 둘레 밝기 0.391 → 0.364) → 맵 발광 0.9/0.8 → 1.6/1.4, 블룸 세기 2.4/1.7 → 3.0/2.2.
        // 2차 점검: 그래도 분수·꽃덤불은 꺼짐과 거의 같았고 1.4배/1.3배에서 차이가 남 → 그 사이(1.25배/1.15배)로 2.0/1.75, 3.5/2.5.
        // 발광 부분만 블룸 (ScreenJuice 켜짐, TEMP): 기준 1.05(감마) ≈ 1.11(Linear). 캐릭터는 전역 빛 0.93 + 주변광 최대 0.6이라 흰 머리도 이 아래.
        static readonly Preset HubJuice = new Preset
        {
            bloomIntensity = 3.5f, bloomThreshold = 1.05f, bloomScatter = 0.7f, vignette = 0.16f, contrast = 3f, saturation = 6f,
            ambient = new Color(0.86f, 0.88f, 1f), lightShare = 0.7f, moodGlow = 2.0f, fxGlow = 0.5f,
        };
        static readonly Preset DungeonJuice = new Preset
        {
            bloomIntensity = 2.5f, bloomThreshold = 1.05f, bloomScatter = 0.68f, vignette = 0.12f, contrast = 3f, saturation = 4f,
            ambient = new Color(0.93f, 0.94f, 1f), lightShare = 0.7f, moodGlow = 1.75f, fxGlow = 0.5f,
        };
        /// <summary>TEMP 맞춤용 배수 (에디터에서 값을 바꿔 보며 고르려고). 맵 발광·이펙트 발광·블룸 세기에 곱한다.</summary>
        public static float MoodGlowTune_TEMP = 1f, FxGlowTune_TEMP = 1f, BloomTune_TEMP = 1f;
        static readonly int MoodGlowId = Shader.PropertyToID("_AKMoodGlow");
        static readonly int FxGlowId = Shader.PropertyToID("_AKFxGlow");

        const int MaxCharLights = 8;
        const float MinAmbient = 0.86f;
        // 캐릭터 빛 세기 범위: 약한 빛(블랙홀 금빛 ~0.4)도 보이게, 센 빛(등불)은 흰 머리가 날아가지 않게
        const float MinCharLight = 0.35f, MaxCharLight = 0.6f;

        Volume volume;
        Bloom bloom;
        Vignette vignette;
        ColorAdjustments color;
        ChannelMixer mixer;
        Light2D global;     // 씬에 있는 전역 빛 (마을 씬 등)
        Light2D ownLight;   // 씬에 전역 빛이 없을 때만 쓰는 대신 빛 (이 오브젝트에 붙어 있다)
        bool rescan = true;
        readonly List<Light2D> charLights = new List<Light2D>();
        readonly List<(float d, MoodLight l)> near = new List<(float, MoodLight)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<PostFx>() != null) return;
            var go = new GameObject("PostFx (runtime)");
            DontDestroyOnLoad(go);
            go.AddComponent<PostFx>();
        }

        void Awake()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "PostFx (runtime)";
            bloom = profile.Add<Bloom>(true);
            vignette = profile.Add<Vignette>(true);
            color = profile.Add<ColorAdjustments>(true);
            mixer = profile.Add<ChannelMixer>(true);
            mixer.active = false;
            bloom.highQualityFiltering.Override(false);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(VignetteColor);
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;
            float s = Mathf.Clamp01(Strength);
            bool inHub = cam != null && HubVillage.Instance != null && HubVillage.Instance.Bounds.Contains((Vector2)cam.transform.position);
            bool juice = ScreenJuice.Enabled;
            var p = juice ? (inHub ? HubJuice : DungeonJuice) : (inHub ? Hub : Dungeon);
            Shader.SetGlobalFloat(MoodGlowId, p.moodGlow * s * (juice ? MoodGlowTune_TEMP : 1f));
            Shader.SetGlobalFloat(FxGlowId, p.fxGlow * s * (juice ? FxGlowTune_TEMP : 1f));

            // 후처리를 꺼도(세기 0) 밝기·색약 보정은 후처리로 하므로 그때는 카메라 후처리를 켜 둔다.
            bool filter = ColorFilterOption != ColorFilter.None;
            // HUD가 계속 넣어 주는 동안만 (HUD가 사라지면 저절로 꺼진다)
            float danger = Time.frameCount - dangerFrame <= 2 ? Mathf.Clamp01(dangerValue) : 0f;
            bool post = s > 0f || filter || Mathf.Abs(BrightnessEv) > 0.001f || danger > 0.001f;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && data.renderPostProcessing != post) data.renderPostProcessing = post;
            }
            float bloomOpt = Mathf.Clamp01(BloomOption) * (ScreenJuice.ReduceFlashing ? ReducedFlashBloom : 1f);
            bloom.intensity.Override(p.bloomIntensity * s * bloomOpt * (juice ? BloomTune_TEMP : 1f));
            bloom.threshold.Override(p.bloomThreshold);
            bloom.scatter.Override(p.bloomScatter);
            vignette.intensity.Override((VignetteOption ? p.vignette * s : 0f) + DangerVignette * danger);
            vignette.color.Override(Color.Lerp(VignetteColor, DangerColor, danger));
            color.contrast.Override(p.contrast * s);
            color.saturation.Override(p.saturation * s);
            color.postExposure.Override(BrightnessEv);
            UpdateColorFilter();

            UpdateGlobalLight(p, s);
            UpdateCharLights(cam, p, s);
        }

        ColorFilter appliedFilter = (ColorFilter)(-1);

        void UpdateColorFilter()
        {
            if (appliedFilter == ColorFilterOption) return;
            appliedFilter = ColorFilterOption;
            var m = FilterMatrix[Mathf.Clamp((int)ColorFilterOption, 0, FilterMatrix.Length - 1)];
            mixer.active = m != null;
            if (m == null) return;
            mixer.redOutRedIn.Override(m[0, 0]); mixer.redOutGreenIn.Override(m[0, 1]); mixer.redOutBlueIn.Override(m[0, 2]);
            mixer.greenOutRedIn.Override(m[1, 0]); mixer.greenOutGreenIn.Override(m[1, 1]); mixer.greenOutBlueIn.Override(m[1, 2]);
            mixer.blueOutRedIn.Override(m[2, 0]); mixer.blueOutGreenIn.Override(m[2, 1]); mixer.blueOutBlueIn.Override(m[2, 2]);
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => rescan = true;

        /// <summary>
        /// 캐릭터가 받는 전역 빛을 물들인다. 씬의 전역 빛(마을 씬)을 쓰고, 없을 때만 대신 빛을 켠다.
        /// 12/9 고침: 예전에는 타이틀(전역 빛 없음)에서 대신 빛을 만들어 계속 켜 두어서, 마을에 들어가면 전역 빛이 둘이 되어
        /// "More than one global light on layer Default" 에러가 났다. 이제 캐릭터가 있을 때만 켜고, 씬에 전역 빛이 있으면 끈다.
        /// </summary>
        void UpdateGlobalLight(Preset p, float s)
        {
            // 씬이 바뀌었거나 쓰던 씬 빛이 사라졌을 때만 다시 찾는다 (매 프레임 찾지 않게)
            if (rescan || (global is not null && global == null))
            {
                rescan = false;
                global = null;
                foreach (var l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
                    if (l != ownLight && l.isActiveAndEnabled && l.lightType == Light2D.LightType.Global) { global = l; break; }
            }
            var target = global;
            bool wantOwn = global == null && PlayerNetwork.All.Count > 0;
            if (wantOwn && ownLight == null)
            {
                ownLight = gameObject.AddComponent<Light2D>();
                ownLight.lightType = Light2D.LightType.Global;
                ApplyToAllLayers(ownLight);
            }
            if (ownLight != null && ownLight.enabled != wantOwn) ownLight.enabled = wantOwn;
            if (wantOwn) target = ownLight;
            if (target == null) return;
            Color c = Color.Lerp(Color.white, p.ambient, s);
            c.r = Mathf.Max(c.r, MinAmbient); c.g = Mathf.Max(c.g, MinAmbient); c.b = Mathf.Max(c.b, MinAmbient);
            target.color = c;
            target.intensity = 1f;
        }

        void UpdateCharLights(UnityEngine.Camera cam, Preset p, float s)
        {
            near.Clear();
            if (cam != null && s > 0f)
            {
                Vector2 c = cam.transform.position;
                float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
                foreach (var l in MoodLight.Active)
                {
                    if (l == null) continue;
                    Vector2 at = l.transform.position;
                    float dx = Mathf.Abs(at.x - c.x), dy = Mathf.Abs(at.y - c.y);
                    if (dx > halfW + l.radius || dy > halfH + l.radius) continue;
                    near.Add((dx * dx + dy * dy, l));
                }
                near.Sort((a, b) => a.d.CompareTo(b.d));
            }
            int n = Mathf.Min(near.Count, MaxCharLights);
            while (charLights.Count < n)
            {
                var go = new GameObject("CharLight");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light2D>();
                l.lightType = Light2D.LightType.Point;
                l.falloffIntensity = 0.6f;
                ApplyToAllLayers(l);
                charLights.Add(l);
            }
            for (int i = 0; i < charLights.Count; i++)
            {
                var cl = charLights[i];
                if (i >= n) { if (cl.enabled) cl.enabled = false; continue; }
                var ml = near[i].l;
                cl.enabled = true;
                cl.transform.position = ml.transform.position;
                cl.pointLightOuterRadius = ml.radius;
                cl.pointLightInnerRadius = ml.radius * 0.15f;
                Vector3 col = ml.color;
                float m = Mathf.Max(col.x, Mathf.Max(col.y, col.z));
                cl.color = m > 0f ? new Color(col.x / m, col.y / m, col.z / m) : Color.white;
                cl.intensity = (m > 0f ? Mathf.Clamp(m * p.lightShare, MinCharLight, MaxCharLight) : 0f) * s;
            }
        }

        /// <summary>코드로 만든 Light2D는 에디터의 Reset이 안 불려서 비출 정렬 레이어 목록이 비어 있다. 모든 레이어를 넣는다.</summary>
        static void ApplyToAllLayers(Light2D light)
        {
            var field = typeof(Light2D).GetField("m_ApplyToSortingLayers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (field == null) return;
            var layers = SortingLayer.layers;
            var ids = new int[layers.Length];
            for (int i = 0; i < layers.Length; i++) ids[i] = layers[i].id;
            field.SetValue(light, ids);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(MoodGlowId, 0f);
            Shader.SetGlobalFloat(FxGlowId, 0f);
            if (global != null) { global.color = Color.white; global.intensity = 1f; }
        }
    }
}
