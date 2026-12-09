using System.Collections.Generic;
using AstralKin.Meta;
using AstralKin.Rooms;
using UnityEngine;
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
    /// 수치는 모두 TEMP. Strength를 0으로 두면 둘 다 꺼진다 (옵션 화면에는 아직 연결 안 함).
    /// 3) 발광 부분만 블룸 (SH 12/9 "화면 생동감" 2번, ScreenJuice.Enabled일 때): 블룸 기준을 밝기 1 위로 올리고,
    ///    맵의 발광 픽셀(_AKMoodGlow → MoodLit)과 이펙트의 밝은 심(_AKFxGlow → FxGlow)만 1보다 밝게 내게 한다.
    ///    흰 머리처럼 원래 밝은 그림은 1을 넘지 않아 번지지 않는다. 꺼져 있으면 예전 값(밝기 0.65 기준)으로 돌아간다.
    /// </summary>
    [DefaultExecutionOrder(210)] // MoodLighting(200) 뒤
    public class PostFx : MonoBehaviour
    {
        /// <summary>0 = 끔 (예전 화면), 1 = 켬.</summary>
        public static float Strength = 1f;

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

        // 12/9 SH "공격 이펙트가 눈 아픈 부분이 있다" → 이펙트 발광 1.0 → 0.5, 던전 블룸 2.0 → 1.7.
        // 발광 부분만 블룸 (ScreenJuice 켜짐, TEMP): 기준 1.05(감마) ≈ 1.11(Linear). 캐릭터는 전역 빛 0.93 + 주변광 최대 0.6이라 흰 머리도 이 아래.
        static readonly Preset HubJuice = new Preset
        {
            bloomIntensity = 2.4f, bloomThreshold = 1.05f, bloomScatter = 0.7f, vignette = 0.16f, contrast = 3f, saturation = 6f,
            ambient = new Color(0.86f, 0.88f, 1f), lightShare = 0.7f, moodGlow = 0.9f, fxGlow = 0.5f,
        };
        static readonly Preset DungeonJuice = new Preset
        {
            bloomIntensity = 1.7f, bloomThreshold = 1.05f, bloomScatter = 0.68f, vignette = 0.12f, contrast = 3f, saturation = 4f,
            ambient = new Color(0.93f, 0.94f, 1f), lightShare = 0.7f, moodGlow = 0.8f, fxGlow = 0.5f,
        };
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
        Light2D global;
        bool ownGlobal;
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
            bloom.highQualityFiltering.Override(false);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.01f, 0.01f, 0.06f));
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
            Shader.SetGlobalFloat(MoodGlowId, p.moodGlow * s);
            Shader.SetGlobalFloat(FxGlowId, p.fxGlow * s);

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && data.renderPostProcessing != (s > 0f)) data.renderPostProcessing = s > 0f;
            }
            bloom.intensity.Override(p.bloomIntensity * s);
            bloom.threshold.Override(p.bloomThreshold);
            bloom.scatter.Override(p.bloomScatter);
            vignette.intensity.Override(p.vignette * s);
            color.contrast.Override(p.contrast * s);
            color.saturation.Override(p.saturation * s);

            UpdateGlobalLight(p, s);
            UpdateCharLights(cam, p, s);
        }

        void UpdateGlobalLight(Preset p, float s)
        {
            if (global == null)
            {
                foreach (var l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
                    if (l.lightType == Light2D.LightType.Global) { global = l; ownGlobal = false; break; }
                if (global == null)
                {
                    global = gameObject.AddComponent<Light2D>();
                    global.lightType = Light2D.LightType.Global;
                    ApplyToAllLayers(global);
                    ownGlobal = true;
                }
            }
            Color c = Color.Lerp(Color.white, p.ambient, s);
            c.r = Mathf.Max(c.r, MinAmbient); c.g = Mathf.Max(c.g, MinAmbient); c.b = Mathf.Max(c.b, MinAmbient);
            global.color = c;
            global.intensity = 1f;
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
            if (global != null && !ownGlobal) { global.color = Color.white; global.intensity = 1f; }
        }
    }
}
