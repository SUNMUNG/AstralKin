using System;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Vfx;
using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 값: 화면, 효과, 소리, 게임, 접근성 (조작 키는 KeyBindings). PlayerPrefs에 저장해서 다시 켜도 유지한다.
    /// 게임이 켜질 때(첫 씬을 읽기 전) 한 번 불러와서 바로 적용한다. 모두 이 컴퓨터에만 적용된다 (같이 하는 사람에게 보내지 않는다).
    /// 소리 파일이 아직 없어서 배경음·효과음·UI 소리 크기는 값만 저장한다. 소리를 넣을 때 Volume(SoundChannel)을 곱하면 된다
    /// (전체 소리는 AudioListener.volume으로 이미 걸려 있다).
    /// 12/9 SH "옵션을 제대로": 다른 게임(Hades, Dead Cells, Enter the Gungeon, Isaac, Vampire Survivors) 옵션을 보고 항목을 늘렸다.
    /// TEMP: 기본값은 기획서에 없어서 임시로 정했다 (아래 Default…).
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "AstralKin.Option.";

        // ---- 기본값 (TEMP: 기획서에 없음) ----
        const DisplayMode DefaultDisplayMode = DisplayMode.Borderless;
        const bool DefaultVSync = true;
        const int DefaultFrameCap = 0; // 0 = 제한 없음
        const bool DefaultShowFps = false;
        const float DefaultBrightness = 0.5f; // 0.5 = 원래 밝기
        const float DefaultPostFx = 1f;
        const float DefaultBloom = 1f;
        const bool DefaultVignette = true;
        const bool DefaultHitLight = true;
        const ParticleLevel DefaultParticles = ParticleLevel.All;
        const float DefaultMaster = 1f;
        const float DefaultMusic = 0.8f;
        const float DefaultSfx = 0.8f;
        const float DefaultUi = 0.8f;
        const bool DefaultMuteInBackground = false;
        const float DefaultShake = 1f;
        const bool DefaultHitStop = true;
        const bool DefaultHitFlash = true;
        const bool DefaultReduceFlashing = false;
        const float DefaultHudOpacity = 1f;
        const bool DefaultRimLight = false; // PlayerVisibility.RimLightOption 처음 값
        const bool DefaultSilhouette = true;
        const bool DefaultFootRing = true;

        /// <summary>밝기 슬라이더 끝(0, 1)에서의 노출 (EV). TEMP.</summary>
        const float BrightnessRangeEv = 0.75f;
        /// <summary>HUD 진하기 슬라이더 0%일 때 실제 진하기 (HUD가 아예 사라지지 않게). TEMP.</summary>
        public const float MinHudOpacity = 0.3f;

        // ================= 화면 =================

        /// <summary>화면 모드. 테두리 없는 전체 화면 = 창 전환(Alt+Tab)이 빠르다. 독점 전체 화면 = 윈도우에서만 차이가 있다.</summary>
        public enum DisplayMode { Borderless, Exclusive, Windowed }

        public static DisplayMode Mode { get; private set; } = DefaultDisplayMode;
        public static bool FullScreen => Mode != DisplayMode.Windowed;
        /// <summary>창 모드일 때 창 크기. 게임 화면(640×360)의 정수배만 고를 수 있다 (픽셀이 고르게 커지도록).</summary>
        public static Vector2Int WindowSize { get; private set; } = new Vector2Int(1280, 720);
        public static bool VSync { get; private set; } = DefaultVSync;
        /// <summary>최대 프레임 (0 = 제한 없음). 수직 동기화가 켜져 있으면 모니터 주사율을 따르므로 쓰지 않는다.</summary>
        public static int FrameCap { get; private set; } = DefaultFrameCap;
        public static readonly int[] FrameCaps = { 0, 30, 60, 120, 144, 165, 240 };
        /// <summary>화면 왼쪽 아래에 FPS 숫자를 띄운다 (SettingsRuntime).</summary>
        public static bool ShowFps { get; private set; } = DefaultShowFps;
        /// <summary>밝기 슬라이더 값 (0~1, 0.5 = 원래 밝기). 후처리 노출로 바꾼다.</summary>
        public static float Brightness { get; private set; } = DefaultBrightness;

        // ================= 효과 =================

        public static float PostFxStrength { get; private set; } = DefaultPostFx;
        public static float Bloom { get; private set; } = DefaultBloom;
        public static bool Vignette { get; private set; } = DefaultVignette;
        public static bool HitLight { get; private set; } = DefaultHitLight;
        public enum ParticleLevel { All, Reduced, Off }
        public static ParticleLevel Particles { get; private set; } = DefaultParticles;

        // ================= 소리 =================

        public enum SoundChannel { Music, Sfx, Ui }
        public static float MasterVolume { get; private set; } = DefaultMaster;
        public static float MusicVolume { get; private set; } = DefaultMusic;
        public static float SfxVolume { get; private set; } = DefaultSfx;
        public static float UiVolume { get; private set; } = DefaultUi;
        /// <summary>게임 창이 아닌 다른 창을 보고 있을 때 소리를 끈다.</summary>
        public static bool MuteInBackground { get; private set; } = DefaultMuteInBackground;
        /// <summary>게임 창이 앞에 있는지 (SettingsRuntime이 넣는다).</summary>
        public static bool AppFocused { get; private set; } = true;

        /// <summary>소리를 낼 때 AudioSource.volume에 곱할 값 (전체 소리는 AudioListener가 따로 곱한다).</summary>
        public static float Volume(SoundChannel channel) => channel switch
        {
            SoundChannel.Music => MusicVolume,
            SoundChannel.Sfx => SfxVolume,
            _ => UiVolume,
        };

        // ================= 접근성 =================

        public static float HudOpacityOption { get; private set; } = DefaultHudOpacity;
        /// <summary>HUD에 실제로 거는 진하기 (MinHudOpacity~1).</summary>
        public static float HudOpacity => Mathf.Lerp(MinHudOpacity, 1f, HudOpacityOption);

        // ================= 언어 =================

        /// <summary>화면 글 언어 (12/8 SH ⑪). 처음 실행할 때 타이틀에서 고른다.</summary>
        public enum GameLanguage { Korean, English }
        public static GameLanguage Language { get; private set; } = GameLanguage.Korean;
        /// <summary>언어를 한 번이라도 골랐는지 (안 골랐으면 타이틀이 고르기 창을 띄운다).</summary>
        public static bool HasChosenLanguage => PlayerPrefs.HasKey(Prefix + "Language");

        public static void SetLanguage(GameLanguage language)
        {
            Language = language;
            PlayerPrefs.SetInt(Prefix + "Language", (int)language);
            Apply(false);
        }

        /// <summary>값이 바뀌면 부른다 (소리 담당 코드가 듣고 크기를 맞추면 된다).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadOnStart()
        {
            Load();
            Apply(true);
        }

        public static void Load()
        {
            // 화면 모드: 예전(12/9 전)에는 전체 화면 켜기/끄기만 저장했다
            if (PlayerPrefs.HasKey(Prefix + "DisplayMode"))
                Mode = (DisplayMode)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "DisplayMode"), 0, 2);
            else
                Mode = GetBool("FullScreen", true) ? DisplayMode.Borderless : DisplayMode.Windowed;
            WindowSize = new Vector2Int(PlayerPrefs.GetInt(Prefix + "WindowW", 0), PlayerPrefs.GetInt(Prefix + "WindowH", 0));
            if (WindowSize.x <= 0 || WindowSize.y <= 0) WindowSize = DefaultWindowSize();
            VSync = GetBool("VSync", DefaultVSync);
            FrameCap = Mathf.Max(0, PlayerPrefs.GetInt(Prefix + "FrameCap", DefaultFrameCap));
            ShowFps = GetBool("ShowFps", DefaultShowFps);
            Brightness = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Brightness", DefaultBrightness));

            PostFxStrength = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "PostFx", DefaultPostFx));
            Bloom = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Bloom", DefaultBloom));
            Vignette = GetBool("Vignette", DefaultVignette);
            HitLight = GetBool("HitLight", DefaultHitLight);
            Particles = (ParticleLevel)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Particles", (int)DefaultParticles), 0, 2);
            OtherPlayerFx.Current = (OtherPlayerFx.Level)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "OtherFx", (int)OtherPlayerFx.Level.All), 0, 2);

            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Master", DefaultMaster));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Music", DefaultMusic));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Sfx", DefaultSfx));
            UiVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "UiVolume", DefaultUi));
            MuteInBackground = GetBool("MuteInBackground", DefaultMuteInBackground);

            CameraShake.Strength = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "ScreenShake", DefaultShake));
            HitStop.Enabled = GetBool("HitStop", DefaultHitStop);
            HitFlash.Enabled = GetBool("HitFlash", DefaultHitFlash);
            DamageNumbers.Current = (DamageNumbers.Mode)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "DamageNumbers", (int)DamageNumbers.Mode.All), 0, 2);
            Language = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Language", 0), 0, 1);

            ScreenJuice.ReduceFlashing = GetBool("ReduceFlashing", DefaultReduceFlashing);
            PostFx.ColorFilterOption = (PostFx.ColorFilter)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "ColorFilter", 0), 0, 3);
            HudOpacityOption = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "HudOpacity", DefaultHudOpacity));
            PlayerVisibility.RimLightOption = GetBool("RimLight", DefaultRimLight);
            PlayerVisibility.SilhouetteEnabled = GetBool("Silhouette", DefaultSilhouette);
            PlayerVisibility.FootRingEnabled = GetBool("FootRing", DefaultFootRing);
        }

        // ---- 화면 ----

        public static void SetDisplayMode(DisplayMode mode) { Mode = mode; PlayerPrefs.SetInt(Prefix + "DisplayMode", (int)mode); SetBool("FullScreen", mode != DisplayMode.Windowed); Apply(true); }

        public static void SetWindowSize(Vector2Int size)
        {
            WindowSize = size;
            PlayerPrefs.SetInt(Prefix + "WindowW", size.x);
            PlayerPrefs.SetInt(Prefix + "WindowH", size.y);
            Apply(true);
        }

        public static void SetVSync(bool on) { VSync = on; SetBool("VSync", on); Apply(false); }
        public static void SetFrameCap(int fps) { FrameCap = Mathf.Max(0, fps); PlayerPrefs.SetInt(Prefix + "FrameCap", FrameCap); Apply(false); }
        public static void SetShowFps(bool on) { ShowFps = on; SetBool("ShowFps", on); Apply(false); }
        public static void SetBrightness(float v) { Brightness = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Brightness", Brightness); Apply(false); }

        /// <summary>창 모드에서 고를 수 있는 크기: 640×360의 정수배 중 모니터에 들어가는 것.</summary>
        public static List<Vector2Int> WindowSizes()
        {
            var list = new List<Vector2Int>();
            var display = Screen.currentResolution;
            int maxW = display.width > 0 ? display.width : 1920;
            int maxH = display.height > 0 ? display.height : 1080;
            for (int k = 1; k <= 6; k++)
            {
                var s = new Vector2Int(640 * k, 360 * k);
                if (s.x <= maxW && s.y <= maxH) list.Add(s);
            }
            if (list.Count == 0) list.Add(new Vector2Int(640, 360));
            return list;
        }

        static Vector2Int DefaultWindowSize()
        {
            var sizes = WindowSizes();
            // 모니터보다 한 단계 작은 크기 (창 테두리가 들어가도록)
            return sizes.Count >= 2 ? sizes[sizes.Count - 2] : sizes[0];
        }

        /// <summary>모니터를 옮긴 뒤 화면 모드·크기를 다시 맞춘다. 창 크기가 새 모니터보다 크면 들어가는 크기로 줄인다.</summary>
        public static void ReapplyScreen()
        {
            if (!WindowSizes().Contains(WindowSize)) { SetWindowSize(DefaultWindowSize()); return; }
            Apply(true);
        }

        public static void ResetScreen()
        {
            foreach (var k in new[] { "DisplayMode", "FullScreen", "WindowW", "WindowH", "VSync", "FrameCap", "ShowFps", "Brightness" }) PlayerPrefs.DeleteKey(Prefix + k);
            Load();
            Apply(true);
        }

        // ---- 효과 ----

        public static void SetPostFx(float v) { PostFxStrength = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "PostFx", PostFxStrength); Apply(false); }
        public static void SetBloom(float v) { Bloom = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Bloom", Bloom); Apply(false); }
        public static void SetVignette(bool on) { Vignette = on; SetBool("Vignette", on); Apply(false); }
        public static void SetHitLight(bool on) { HitLight = on; SetBool("HitLight", on); Apply(false); }
        public static void SetParticles(ParticleLevel level) { Particles = level; PlayerPrefs.SetInt(Prefix + "Particles", (int)level); Apply(false); }

        /// <summary>다른 사람 이펙트: 전부 / 줄임 / 끔. 바로 적용된다 (이미 날아가는 검기도 다음 장부터 바뀐다).</summary>
        public static void SetOtherPlayerFx(OtherPlayerFx.Level level)
        {
            OtherPlayerFx.Current = level;
            PlayerPrefs.SetInt(Prefix + "OtherFx", (int)level);
            Apply(false);
        }

        public static void ResetEffects()
        {
            foreach (var k in new[] { "PostFx", "Bloom", "Vignette", "HitLight", "Particles", "OtherFx" }) PlayerPrefs.DeleteKey(Prefix + k);
            Load();
            Apply(false);
        }

        // ---- 소리 ----

        public static void SetMasterVolume(float v) { MasterVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume); Apply(false); }
        public static void SetMusicVolume(float v) { MusicVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Music", MusicVolume); Apply(false); }
        public static void SetSfxVolume(float v) { SfxVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Sfx", SfxVolume); Apply(false); }
        public static void SetUiVolume(float v) { UiVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "UiVolume", UiVolume); Apply(false); }
        public static void SetMuteInBackground(bool on) { MuteInBackground = on; SetBool("MuteInBackground", on); Apply(false); }

        /// <summary>게임 창이 앞으로 오거나 뒤로 갈 때 (SettingsRuntime.OnApplicationFocus).</summary>
        public static void SetAppFocused(bool focused)
        {
            if (AppFocused == focused) return;
            AppFocused = focused;
            ApplyAudio();
        }

        public static void ResetSound()
        {
            foreach (var k in new[] { "Master", "Music", "Sfx", "UiVolume", "MuteInBackground" }) PlayerPrefs.DeleteKey(Prefix + k);
            Load();
            Apply(false);
        }

        // ---- 게임 ----

        /// <summary>화면 흔들림 세기 (0 = 끔, 1 = 100%). 바로 적용된다.</summary>
        public static void SetScreenShake(float v) { CameraShake.Strength = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "ScreenShake", CameraShake.Strength); if (CameraShake.Strength <= 0f) CameraShake.Clear(); Apply(false); }
        public static void SetHitStop(bool on) { HitStop.Enabled = on; SetBool("HitStop", on); Apply(false); }
        public static void SetHitFlash(bool on) { HitFlash.Enabled = on; SetBool("HitFlash", on); Apply(false); }

        /// <summary>피해 숫자: 전부 / 내 것만 / 끔. 바로 적용된다.</summary>
        public static void SetDamageNumbers(DamageNumbers.Mode mode)
        {
            DamageNumbers.Current = mode;
            PlayerPrefs.SetInt(Prefix + "DamageNumbers", (int)mode);
            Apply(false);
        }

        /// <summary>게임 칸 기본값 (언어는 처음 실행 때 고른 것이라 그대로 둔다).</summary>
        public static void ResetGame()
        {
            foreach (var k in new[] { "ScreenShake", "HitStop", "HitFlash", "DamageNumbers" }) PlayerPrefs.DeleteKey(Prefix + k);
            Load();
            if (CameraShake.Strength <= 0f) CameraShake.Clear();
            Apply(false);
        }

        // ---- 접근성 ----

        public static void SetReduceFlashing(bool on) { ScreenJuice.ReduceFlashing = on; SetBool("ReduceFlashing", on); Apply(false); }
        public static void SetColorFilter(PostFx.ColorFilter filter) { PostFx.ColorFilterOption = filter; PlayerPrefs.SetInt(Prefix + "ColorFilter", (int)filter); Apply(false); }
        public static void SetHudOpacity(float v) { HudOpacityOption = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "HudOpacity", HudOpacityOption); Apply(false); }
        public static void SetRimLight(bool on) { PlayerVisibility.RimLightOption = on; SetBool("RimLight", on); Apply(false); }
        public static void SetSilhouette(bool on) { PlayerVisibility.SilhouetteEnabled = on; SetBool("Silhouette", on); Apply(false); }
        public static void SetFootRing(bool on) { PlayerVisibility.FootRingEnabled = on; SetBool("FootRing", on); Apply(false); }

        public static void ResetAccessibility()
        {
            foreach (var k in new[] { "ReduceFlashing", "ColorFilter", "HudOpacity", "RimLight", "Silhouette", "FootRing" }) PlayerPrefs.DeleteKey(Prefix + k);
            Load();
            Apply(false);
        }

        // ---- 적용 ----

        static void Apply(bool screen)
        {
            if (screen && !Application.isEditor)
            {
                switch (Mode)
                {
                    case DisplayMode.Windowed:
                        Screen.SetResolution(WindowSize.x, WindowSize.y, FullScreenMode.Windowed);
                        break;
                    default:
                        var r = Screen.currentResolution;
                        // 독점 전체 화면은 윈도우에서만 된다. 다른 OS는 테두리 없는 전체 화면으로 둔다.
                        var mode = Mode == DisplayMode.Exclusive && Application.platform == RuntimePlatform.WindowsPlayer
                            ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow;
                        Screen.SetResolution(r.width, r.height, mode);
                        break;
                }
            }
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync || FrameCap <= 0 ? -1 : FrameCap;

            PostFx.Strength = PostFxStrength;
            PostFx.BloomOption = Bloom;
            PostFx.VignetteOption = Vignette;
            PostFx.BrightnessEv = (Brightness - 0.5f) * 2f * BrightnessRangeEv;
            MoodLighting.HitLightOption = HitLight;
            PixelParticles.Amount = Particles == ParticleLevel.All ? 1f : Particles == ParticleLevel.Reduced ? 0.5f : 0f;

            ApplyAudio();
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static void ApplyAudio() => AudioListener.volume = MuteInBackground && !AppFocused ? 0f : MasterVolume;

        static bool GetBool(string key, bool def) => PlayerPrefs.GetInt(Prefix + key, def ? 1 : 0) != 0;
        static void SetBool(string key, bool v) => PlayerPrefs.SetInt(Prefix + key, v ? 1 : 0);
    }
}
