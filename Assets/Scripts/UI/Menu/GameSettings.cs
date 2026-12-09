using System;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 값: 화면, 소리, 게임. PlayerPrefs에 저장해서 다시 켜도 유지한다.
    /// 게임이 켜질 때(첫 씬을 읽기 전) 한 번 불러와서 바로 적용한다.
    /// 소리 파일이 아직 없어서 배경음·효과음 크기는 값만 저장한다. 소리를 넣을 때 MusicVolume·SfxVolume을 쓰면 된다.
    /// TEMP (NK 12/2): 기본값은 기획서에 없어서 임시로 정했다 (아래 Default…).
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "AstralKin.Option.";

        // TEMP: 기본값 (기획서에 없음)
        const bool DefaultFullScreen = true;
        const bool DefaultVSync = true;
        const float DefaultMaster = 1f;
        const float DefaultMusic = 0.8f;
        const float DefaultSfx = 0.8f;

        public static bool FullScreen { get; private set; } = DefaultFullScreen;
        /// <summary>창 모드일 때 창 크기. 게임 화면(640×360)의 정수배만 고를 수 있다.</summary>
        public static Vector2Int WindowSize { get; private set; } = new Vector2Int(1280, 720);
        public static bool VSync { get; private set; } = DefaultVSync;
        public static float MasterVolume { get; private set; } = DefaultMaster;
        public static float MusicVolume { get; private set; } = DefaultMusic;
        public static float SfxVolume { get; private set; } = DefaultSfx;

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
            FullScreen = GetBool("FullScreen", DefaultFullScreen);
            WindowSize = new Vector2Int(PlayerPrefs.GetInt(Prefix + "WindowW", 0), PlayerPrefs.GetInt(Prefix + "WindowH", 0));
            if (WindowSize.x <= 0 || WindowSize.y <= 0) WindowSize = DefaultWindowSize();
            VSync = GetBool("VSync", DefaultVSync);
            MasterVolume = PlayerPrefs.GetFloat(Prefix + "Master", DefaultMaster);
            MusicVolume = PlayerPrefs.GetFloat(Prefix + "Music", DefaultMusic);
            SfxVolume = PlayerPrefs.GetFloat(Prefix + "Sfx", DefaultSfx);
            Language = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Language", 0), 0, 1);
            HitFlash.Enabled = GetBool("HitFlash", true);
            HitStop.Enabled = GetBool("HitStop", true);
            CameraShake.Strength = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "ScreenShake", 1f));
            PlayerVisibility.RimLightOption = GetBool("RimLight", PlayerVisibility.RimLightOption);
            PlayerVisibility.SilhouetteEnabled = GetBool("Silhouette", PlayerVisibility.SilhouetteEnabled);
            OtherPlayerFx.Current = (OtherPlayerFx.Level)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "OtherFx", (int)OtherPlayerFx.Level.All), 0, 2);
            DamageNumbers.Current = (DamageNumbers.Mode)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "DamageNumbers", (int)DamageNumbers.Mode.All), 0, 2);
        }

        // ---- 화면 ----

        public static void SetFullScreen(bool on) { FullScreen = on; SetBool("FullScreen", on); Apply(true); }

        public static void SetWindowSize(Vector2Int size)
        {
            WindowSize = size;
            PlayerPrefs.SetInt(Prefix + "WindowW", size.x);
            PlayerPrefs.SetInt(Prefix + "WindowH", size.y);
            Apply(true);
        }

        public static void SetVSync(bool on) { VSync = on; SetBool("VSync", on); Apply(false); }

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

        // ---- 소리 ----

        public static void SetMasterVolume(float v) { MasterVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume); Apply(false); }
        public static void SetMusicVolume(float v) { MusicVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Music", MusicVolume); Apply(false); }
        public static void SetSfxVolume(float v) { SfxVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "Sfx", SfxVolume); Apply(false); }

        // ---- 게임 (NK 쪽에 이미 있는 값을 켜고 끈다) ----

        public static void SetHitFlash(bool on) { HitFlash.Enabled = on; SetBool("HitFlash", on); Apply(false); }
        public static void SetHitStop(bool on) { HitStop.Enabled = on; SetBool("HitStop", on); Apply(false); }
        /// <summary>화면 흔들림 세기 (0 = 끔, 1 = 100%). 바로 적용된다.</summary>
        public static void SetScreenShake(float v) { CameraShake.Strength = Mathf.Clamp01(v); PlayerPrefs.SetFloat(Prefix + "ScreenShake", CameraShake.Strength); if (CameraShake.Strength <= 0f) CameraShake.Clear(); Apply(false); }
        public static void SetRimLight(bool on) { PlayerVisibility.RimLightOption = on; SetBool("RimLight", on); Apply(false); }
        public static void SetSilhouette(bool on) { PlayerVisibility.SilhouetteEnabled = on; SetBool("Silhouette", on); Apply(false); }

        /// <summary>다른 사람 이펙트: 전부 / 줄임 / 끔. 바로 적용된다 (이미 날아가는 검기도 다음 장부터 바뀐다).</summary>
        public static void SetOtherPlayerFx(OtherPlayerFx.Level level)
        {
            OtherPlayerFx.Current = level;
            PlayerPrefs.SetInt(Prefix + "OtherFx", (int)level);
            Apply(false);
        }

        /// <summary>피해 숫자: 전부 / 내 것만 / 끔. 바로 적용된다.</summary>
        public static void SetDamageNumbers(DamageNumbers.Mode mode)
        {
            DamageNumbers.Current = mode;
            PlayerPrefs.SetInt(Prefix + "DamageNumbers", (int)mode);
            Apply(false);
        }

        static void Apply(bool screen)
        {
            if (screen && !Application.isEditor)
            {
                if (FullScreen)
                {
                    var r = Screen.currentResolution;
                    Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                }
                else Screen.SetResolution(WindowSize.x, WindowSize.y, FullScreenMode.Windowed);
            }
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            AudioListener.volume = MasterVolume;
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static bool GetBool(string key, bool def) => PlayerPrefs.GetInt(Prefix + key, def ? 1 : 0) != 0;
        static void SetBool(string key, bool v) => PlayerPrefs.SetInt(Prefix + key, v ? 1 : 0);
    }
}
