using System;
using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Player;
using AstralKin.Sound;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.Story
{
    /// <summary>
    /// 컷신 그림 칸 안에서 일어나는 연출 (StoryView의 한 부분).
    /// 배경 그림 위에 인물(별의 아이 = 게임의 대기·달리기 그림, 현자 = 마을 그림)을 세우고, 별 반짝이·빨려드는 별·별똥별·번쩍임·어두워짐을 코드로 움직인다.
    /// 글마다 붙은 Cue 이름(StoryText)을 RunCue가 받아 실행한다. 좌표는 그림 칸 왼쪽 아래가 (0,0)인 픽셀이다.
    /// 모든 그림은 1픽셀 = 화면 1픽셀로 놓고 (늘리거나 돌리지 않는다, 좌우 뒤집기만), 자리는 정수 픽셀에 맞춘다.
    /// TEMP: 자리·속도·개수는 그림에 맞춰 눈으로 잡은 값이다.
    /// </summary>
    public partial class StoryView
    {
        // 그림마다 연출이 일어나는 자리 (그림에서 잰 값)
        static readonly Vector2 HoleCenter = new Vector2(226, 156);      // 블랙홀 하늘: 블랙홀 한가운데
        static readonly Vector2 CraterCenter = new Vector2(228, 96);     // 별이 떨어진 들판: 구덩이
        static readonly Vector2 SageSpot = new Vector2(196, 52);         // 관측소 앞: 현자 발밑
        static readonly Vector2 ChildEnter = new Vector2(352, 4);        // 관측소 앞: 아이가 들어오는 곳
        static readonly Vector2 ChildSpot = new Vector2(262, 38);        // 관측소 앞: 아이가 멈추는 곳
        static readonly Vector2 TelescopeTip = new Vector2(268, 242);    // 관측소 앞: 망원경 끝
        static readonly Vector2 HeartHero = new Vector2(184, 62);        // 블랙홀 속 바닥: 별의 아이
        static readonly Vector2 HeartDark = new Vector2(270, 64);        // 블랙홀 속 바닥: 첫 번째 별의 아이
        static readonly Vector2 VillageDome = new Vector2(388, 178);     // 밤 마을: 관측소 지붕

        static readonly Color DarkShell = new Color(0.20f, 0.10f, 0.36f, 1f);
        static readonly Color PaleChild = new Color(0.66f, 0.62f, 0.98f, 1f);
        static readonly Color NightVeil = new Color(0.01f, 0.02f, 0.10f, 0.5f);

        class Actor
        {
            public RectTransform rt;
            public Image img;
            public Vector2 feet, target;
            public float speed;
            public Sprite still;
            public Sprite[] idle, run;
            public float idleFps = 2.67f, runFps = 15f, clock;
            public int pad;          // 그림 아래쪽 빈 줄 수 (발밑까지)
            public bool flip;
            public Color color = Color.white, colorTarget = Color.white;
            public float colorSpeed = 1f;
        }

        enum Motion { Twinkle, Linear, Spiral }

        class Particle
        {
            public Image img;
            public Motion motion;
            public Vector2 pos, vel, center;
            public float angle, radius, spin, radial;
            public float life, maxLife, phase;
            public Color color;
            public bool fading;
        }

        class Emitter
        {
            public string name;
            public float interval, timer;
            public Action spawn;
        }

        class Timed
        {
            public float at;
            public Action act;
        }

        StoryArt art;
        RectTransform stage, actorLayer, fxLayer, topLayer;
        Image bgA, bgB, tintImage, flashImage, curtainImage;
        StoryBg currentBg;
        float bgFade = 1f, bgFadeSeconds;
        Color tint, tintTarget;
        float tintSpeed;
        float flash;
        float stageClock;
        Actor hero, sage, dark;
        readonly List<Actor> actors = new List<Actor>();
        readonly List<Particle> particles = new List<Particle>();
        readonly List<Emitter> emitters = new List<Emitter>();
        readonly List<Timed> timeline = new List<Timed>();

        void BuildStage(Transform page, Vector2 pos)
        {
            art = StoryArt.Load();
            stage = kit.Rect(page, "Stage", pos, new Vector2(PanelW, PanelH));
            stage.gameObject.AddComponent<RectMask2D>();
            var full = new Vector2(PanelW, PanelH);
            kit.Box(stage, "Base", Vector2.zero, full, MenuKit.Back);
            bgA = kit.Box(stage, "BgA", Vector2.zero, full, Color.white);
            bgB = kit.Box(stage, "BgB", Vector2.zero, full, Color.clear);
            actorLayer = kit.Rect(stage, "Actors", Vector2.zero, full);
            fxLayer = kit.Rect(stage, "Fx", Vector2.zero, full);
            tintImage = kit.Box(stage, "Tint", Vector2.zero, full, Color.clear);
            flashImage = kit.Box(stage, "Flash", Vector2.zero, full, Color.clear);
            topLayer = kit.Rect(stage, "Top", Vector2.zero, full);
            curtainImage = kit.Box(stage, "Curtain", Vector2.zero, full, Color.clear);
        }

        /// <summary>그림 칸을 비운다 (다음 그림으로 넘어가거나 컷신이 끝날 때).</summary>
        void ClearStage()
        {
            foreach (var a in actors) if (a.rt != null) Destroy(a.rt.gameObject);
            foreach (var p in particles) if (p.img != null) Destroy(p.img.gameObject);
            actors.Clear();
            particles.Clear();
            emitters.Clear();
            timeline.Clear();
            hero = sage = dark = null;
            stageClock = 0f;
            flash = 0f;
            tint = tintTarget = Color.clear;
            bgFade = 1f;
            if (topLayer != null)
                for (int i = topLayer.childCount - 1; i >= 0; i--) Destroy(topLayer.GetChild(i).gameObject);
            if (tintImage != null) tintImage.color = Color.clear;
            if (flashImage != null) flashImage.color = Color.clear;
            if (bgB != null) bgB.color = Color.clear;
        }

        /// <summary>그림 칸을 놓는다 (컷신 화면이 닫힐 때. 오브젝트는 화면과 함께 지워진다).</summary>
        void DropStage()
        {
            stage = actorLayer = fxLayer = topLayer = null;
            bgA = bgB = tintImage = flashImage = curtainImage = null;
        }

        void SetBackground(StoryBg bg)
        {
            currentBg = bg;
            var sprite = art.Background(bg);
            bgA.sprite = sprite;
            bgA.color = sprite != null ? Color.white : MenuKit.Back; // 그림이 없으면 남색 바탕에 글만
            bgB.color = Color.clear;
        }

        // ---- 인물 ----

        Actor AddActor(string name, Vector2 feet, Sprite still, int pad)
        {
            var a = new Actor { feet = feet, target = feet, still = still, pad = pad };
            var size = still != null ? still.rect.size : new Vector2(16, 16);
            a.rt = kit.Rect(actorLayer, name, Vector2.zero, size);
            a.rt.pivot = new Vector2(0.5f, 0f);
            a.img = a.rt.gameObject.AddComponent<Image>();
            a.img.sprite = still;
            a.img.raycastTarget = false;
            actors.Add(a);
            PlaceActor(a);
            return a;
        }

        /// <summary>별의 아이: 게임의 대기 숨쉬기·달리기 그림을 쓴다. dir = 보는 쪽, flip = 좌우 뒤집기 (서쪽을 볼 때).</summary>
        Actor AddChild(string name, Vector2 feet, Dir5 dir, bool flip)
        {
            var set = art.starChild;
            var still = set != null ? set.Rotation(dir) : null;
            var a = AddActor(name, feet, still, 14); // 80×80 칸에서 발밑까지 아래 14줄이 비어 있다
            a.flip = flip;
            if (set != null)
            {
                var idle = set.Find(PlayerAction.Idle);
                var run = set.Find(PlayerAction.Run);
                if (idle != null) { a.idle = idle.Get(dir); a.idleFps = idle.fps; }
                if (run != null && run.action == PlayerAction.Run) { a.run = run.Get(dir); a.runFps = run.fps; }
            }
            PlaceActor(a);
            return a;
        }

        void PlaceActor(Actor a)
        {
            var sprite = a.img.sprite;
            float w = sprite != null ? sprite.rect.width : 16f;
            // 가운데 기준으로 뒤집으므로, 폭이 홀수면 반 픽셀 밀어 그림이 정수 픽셀에 놓이게 한다
            float half = Mathf.RoundToInt(w) % 2 == 1 ? 0.5f : 0f;
            a.rt.anchoredPosition = new Vector2(Mathf.Round(a.feet.x) + half, Mathf.Round(a.feet.y) - a.pad);
            a.rt.localScale = new Vector3(a.flip ? -1f : 1f, 1f, 1f);
            a.img.color = a.color;
        }

        void TickActor(Actor a, float dt)
        {
            bool moving = a.speed > 0f && (a.target - a.feet).sqrMagnitude > 0.01f;
            if (moving) a.feet = Vector2.MoveTowards(a.feet, a.target, a.speed * dt);
            a.clock += dt;
            var frames = moving && a.run != null && a.run.Length > 0 ? a.run : a.idle;
            float fps = moving ? a.runFps : a.idleFps;
            Sprite sprite = a.still;
            if (frames != null && frames.Length > 0) sprite = frames[Mathf.FloorToInt(a.clock * fps) % frames.Length];
            if (sprite != null && a.img.sprite != sprite)
            {
                a.img.sprite = sprite;
                a.rt.sizeDelta = sprite.rect.size;
            }
            if (a.color != a.colorTarget)
            {
                float step = a.colorSpeed * dt;
                a.color = new Color(
                    Mathf.MoveTowards(a.color.r, a.colorTarget.r, step),
                    Mathf.MoveTowards(a.color.g, a.colorTarget.g, step),
                    Mathf.MoveTowards(a.color.b, a.colorTarget.b, step),
                    Mathf.MoveTowards(a.color.a, a.colorTarget.a, step));
            }
            PlaceActor(a);
        }

        // ---- 별 조각 ----

        Particle AddParticle(Motion motion, Vector2 pos, Color color, bool big = false)
        {
            var sprite = big ? kit.Art.spark : kit.Art.sparkSmall;
            var img = kit.Deco(fxLayer, "P", Vector2.zero, sprite, color);
            var p = new Particle { img = img, motion = motion, pos = pos, color = color, life = -1f, maxLife = -1f };
            particles.Add(p);
            return p;
        }

        static Color StarColor()
        {
            float r = UnityEngine.Random.value;
            return r < 0.5f ? MenuKit.TextColor : r < 0.8f ? MenuKit.Yellow : MenuKit.Cyan;
        }

        void AddTwinkles(int count, float yMin, float yMax)
        {
            for (int i = 0; i < count; i++)
            {
                var pos = new Vector2(UnityEngine.Random.Range(6f, PanelW - 6f), UnityEngine.Random.Range(yMin, yMax));
                var p = AddParticle(Motion.Twinkle, pos, StarColor(), UnityEngine.Random.value < 0.3f);
                p.phase = UnityEngine.Random.Range(0f, 6.28f);
                p.spin = UnityEngine.Random.Range(1.2f, 3.2f);
            }
        }

        void AddSpiral(Vector2 center, float radius, float radial, float spin, Color color, bool big = false)
        {
            var p = AddParticle(Motion.Spiral, center, color, big);
            p.center = center;
            p.radius = radius;
            p.radial = radial;
            p.spin = spin;
            p.angle = UnityEngine.Random.Range(0f, 6.28f);
            p.maxLife = p.life = 8f;
        }

        void AddLinear(Vector2 pos, Vector2 vel, float life, Color color, bool big = false)
        {
            var p = AddParticle(Motion.Linear, pos, color, big);
            p.vel = vel;
            p.maxLife = p.life = life;
        }

        void Burst(Vector2 center, int count, float speedMin, float speedMax, float life, Color? color = null)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = UnityEngine.Random.Range(0f, 6.28f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                AddLinear(center + dir * 3f, dir * UnityEngine.Random.Range(speedMin, speedMax), life * UnityEngine.Random.Range(0.6f, 1f), color ?? StarColor(), UnityEngine.Random.value < 0.25f);
            }
        }

        /// <summary>밝은 별 하나가 from에서 to로 날아가며 꼬리를 남긴다. 닿으면 onArrive.</summary>
        void Shoot(Vector2 from, Vector2 to, float seconds, Action onArrive)
        {
            var head = AddParticle(Motion.Linear, from, MenuKit.TextColor, true);
            head.vel = (to - from) / seconds;
            head.maxLife = -1f;
            head.life = -1f;
            string trail = "trail" + stageClock;
            emitters.Add(new Emitter
            {
                name = trail, interval = 0.03f,
                spawn = () => AddLinear(head.pos + UnityEngine.Random.insideUnitCircle * 1.5f, -head.vel * 0.08f, 0.55f, UnityEngine.Random.value < 0.5f ? MenuKit.Yellow : MenuKit.Cyan)
            });
            After(seconds, () =>
            {
                StopEmitter(trail);
                head.maxLife = head.life = 0.01f;
                onArrive?.Invoke();
            });
        }

        void StartEmitter(string name, float interval, Action spawn) =>
            emitters.Add(new Emitter { name = name, interval = interval, spawn = spawn });

        void StopEmitter(string name) => emitters.RemoveAll(e => e.name == name);

        void After(float seconds, Action act) => timeline.Add(new Timed { at = stageClock + seconds, act = act });

        void Flash(float strength) => flash = Mathf.Max(flash, strength);

        // ---- 연출 이름 ----

        /// <summary>글에 붙은 연출을 실행한다 (StoryText의 Cue·Setup). 모르는 이름은 넘어간다.</summary>
        void RunCue(string cue)
        {
            if (string.IsNullOrEmpty(cue) || stage == null) return;
            if (cue.StartsWith("ribbon:")) { ShowRibbon(cue.Substring(7)); return; }
            switch (cue)
            {
                case "twinkle": // 밤하늘 별이 반짝인다
                    AddTwinkles(22, 150f, PanelH - 6f);
                    break;

                case "swallow": // 별들이 소용돌이치며 블랙홀로 빨려든다
                    AddTwinkles(10, 120f, PanelH - 6f);
                    StartEmitter("swallow", 0.11f, () => AddSpiral(HoleCenter, UnityEngine.Random.Range(120f, 250f), -48f, 1.25f, StarColor(), UnityEngine.Random.value < 0.2f));
                    break;

                case "meteor": // 별 하나가 블랙홀 곁을 빠져나와 들판 쪽으로 떨어진다
                    Shoot(HoleCenter + new Vector2(34, 22), new Vector2(40, -12), 1.25f, () =>
                    {
                        Flash(0.75f);
                        Sfx.Play("warp", 0.6f);
                    });
                    break;

                case "crater_glow": // 구덩이에서 별빛이 피어오른다
                    StartEmitter("crater", 0.16f, () => AddLinear(
                        CraterCenter + new Vector2(UnityEngine.Random.Range(-30f, 30f), UnityEngine.Random.Range(-6f, 6f)),
                        new Vector2(UnityEngine.Random.Range(-3f, 3f), UnityEngine.Random.Range(12f, 26f)), 1.7f,
                        UnityEngine.Random.value < 0.6f ? MenuKit.Cyan : MenuKit.TextColor));
                    break;

                case "child_wake": // 번쩍이고, 구덩이 한가운데에 별의 아이가 선다
                    Flash(0.9f);
                    Sfx.Play("evolve", 0.6f);
                    Burst(CraterCenter + new Vector2(0, 10), 26, 20f, 70f, 1.1f);
                    hero = AddChild("StarChild", CraterCenter + new Vector2(0, -2), Dir5.S, false);
                    hero.color = new Color(1f, 1f, 1f, 0f);
                    hero.colorTarget = Color.white;
                    hero.colorSpeed = 1.1f;
                    break;

                case "sage_meets_child": // 관측소 앞: 현자가 서 있고, 별의 아이가 걸어 들어온다
                    AddTwinkles(12, 170f, PanelH - 6f);
                    sage = AddActor("Sage", SageSpot, art.sage, 1);
                    hero = AddChild("StarChild", ChildEnter, Dir5.E, true);
                    hero.target = ChildSpot;
                    hero.speed = 46f;
                    break;

                case "sage_look_up": // 망원경 끝이 반짝이고 하늘의 별이 잠깐 늘어난다
                    Burst(TelescopeTip, 8, 8f, 26f, 0.9f, MenuKit.Yellow);
                    AddTwinkles(8, 190f, PanelH - 6f);
                    if (sage != null)
                    {
                        var s = sage;
                        s.feet += new Vector2(0, 1);
                        s.target = s.feet;
                        After(0.45f, () => { s.feet -= new Vector2(0, 1); s.target = s.feet; });
                    }
                    break;

                case "sage_turn_away": // 현자가 고개를 돌리고 한 걸음 물러난다
                    if (sage != null)
                    {
                        sage.flip = true;
                        sage.target = sage.feet + new Vector2(-9, 0);
                        sage.speed = 9f;
                    }
                    break;

                case "lights_dim": // 불이 꺼지듯 어두워진다
                    tintTarget = NightVeil;
                    tintSpeed = 0.3f;
                    break;

                case "hole_fades": // 삼켜졌던 별이 블랙홀에서 풀려 나온다
                    AddTwinkles(8, 120f, PanelH - 6f);
                    StartEmitter("release", 0.2f, () => AddSpiral(HoleCenter, 18f, 42f, -0.9f, StarColor()));
                    break;

                case "stars_return": // 별이 한꺼번에 쏟아져 나와 하늘에 자리를 잡는다
                    Flash(0.7f);
                    Sfx.Play("map_clear", 0.6f);
                    if (currentBg == StoryBg.BlackHoleSky)
                    {
                        Burst(HoleCenter, 36, 40f, 130f, 2.2f);
                        AddTwinkles(26, 60f, PanelH - 6f);
                    }
                    else AddTwinkles(40, 140f, PanelH - 6f);
                    break;

                case "dark_child": // 블랙홀 속: 별의 아이와, 검은 껍질에 싸인 아이가 마주 선다
                    hero = AddChild("StarChild", HeartHero, Dir5.E, false);
                    dark = AddChild("FirstChild", HeartDark, Dir5.E, true);
                    dark.color = dark.colorTarget = DarkShell;
                    StartEmitter("shell", 0.07f, () => AddSpiral(HeartDark + new Vector2(0, 26), UnityEngine.Random.Range(26f, 58f), -30f, 3.2f, UnityEngine.Random.value < 0.6f ? MenuKit.Fill : MenuKit.LineMid));
                    break;

                case "dark_child_reveal": // 껍질이 부서지고 아이의 모습이 드러난다
                    Flash(0.95f);
                    Sfx.Play("boss_die", 0.5f);
                    StopEmitter("shell");
                    Burst(HeartDark + new Vector2(0, 26), 34, 30f, 110f, 1.3f, MenuKit.FillTop);
                    if (dark != null)
                    {
                        dark.colorTarget = PaleChild;
                        dark.colorSpeed = 0.7f;
                    }
                    break;

                case "star_rise": // 관측소에서 빛 하나가 하늘로 올라간다
                    Burst(VillageDome, 10, 8f, 30f, 1f, MenuKit.Cyan);
                    Shoot(VillageDome, new Vector2(300, PanelH + 12), 2.4f, () =>
                    {
                        Flash(0.35f);
                        AddTwinkles(10, 170f, PanelH - 6f);
                    });
                    break;

                case "dawn": // 밤 마을 그림이 아침 그림으로 천천히 바뀌고 별이 흐려진다
                    var morning = art.Background(StoryBg.VillageDawn);
                    if (morning != null)
                    {
                        bgB.sprite = morning;
                        bgFade = 0f;
                        bgFadeSeconds = 3.6f;
                    }
                    foreach (var p in particles)
                        if (p.motion == Motion.Twinkle && !p.fading) { p.fading = true; p.maxLife = p.life = UnityEngine.Random.Range(1.5f, 3.4f); }
                    tintTarget = Color.clear;
                    tintSpeed = 0.4f;
                    Sfx.Play("run_clear", 0.6f);
                    break;
            }
        }

        void ShowRibbon(string text)
        {
            kit.Ribbon(topLayer, "Ribbon", PanelW / 2f, PanelH - 34f, text);
            Burst(new Vector2(PanelW / 2f, PanelH - 23f), 18, 20f, 70f, 1.2f, MenuKit.Yellow);
        }

        // ---- 매 프레임 ----

        void TickStage(float dt)
        {
            if (stage == null) return;
            stageClock += dt;

            for (int i = timeline.Count - 1; i >= 0; i--)
            {
                if (timeline[i].at > stageClock) continue;
                var act = timeline[i].act;
                timeline.RemoveAt(i);
                act?.Invoke();
            }

            for (int i = 0; i < emitters.Count; i++)
            {
                var e = emitters[i];
                e.timer += dt;
                int guard = 0;
                while (e.timer >= e.interval && guard++ < 4)
                {
                    e.timer -= e.interval;
                    e.spawn();
                }
            }

            foreach (var a in actors) TickActor(a, dt);

            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                float alpha = 1f;
                switch (p.motion)
                {
                    case Motion.Twinkle:
                        alpha = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(stageClock * p.spin + p.phase));
                        break;
                    case Motion.Linear:
                        p.pos += p.vel * dt;
                        break;
                    case Motion.Spiral:
                        p.radius += p.radial * dt;
                        // 안쪽일수록 빨리 돈다
                        p.angle += p.spin * dt * Mathf.Clamp(90f / Mathf.Max(12f, p.radius), 0.5f, 4f);
                        p.pos = p.center + new Vector2(Mathf.Cos(p.angle), Mathf.Sin(p.angle) * 0.62f) * p.radius;
                        if (p.radial < 0f) alpha = Mathf.Clamp01((p.radius - 10f) / 40f);
                        else alpha = Mathf.Clamp01(1f - p.radius / 250f);
                        if (p.radius < 9f || p.radius > 260f) p.life = 0f;
                        break;
                }
                if (p.maxLife > 0f)
                {
                    p.life -= dt;
                    if (p.motion != Motion.Spiral) alpha *= Mathf.Clamp01(p.life / p.maxLife * 1.6f);
                    if (p.life <= 0f)
                    {
                        Destroy(p.img.gameObject);
                        particles.RemoveAt(i);
                        continue;
                    }
                }
                var size = p.img.rectTransform.sizeDelta;
                p.img.rectTransform.anchoredPosition = new Vector2(Mathf.Round(p.pos.x) - Mathf.Floor(size.x / 2f), Mathf.Round(p.pos.y) - Mathf.Floor(size.y / 2f));
                p.img.color = new Color(p.color.r, p.color.g, p.color.b, p.color.a * alpha);
            }

            if (bgFade < 1f)
            {
                bgFade = Mathf.Min(1f, bgFade + dt / Mathf.Max(0.01f, bgFadeSeconds));
                bgB.color = new Color(1f, 1f, 1f, bgFade);
            }
            if (tint != tintTarget)
            {
                float step = tintSpeed * dt;
                // 투명한 쪽은 색을 상대 색에 맞춰 두어야 검게 번지지 않는다
                if (tint.a <= 0f) tint = new Color(tintTarget.r, tintTarget.g, tintTarget.b, 0f);
                var goal = tintTarget.a <= 0f ? new Color(tint.r, tint.g, tint.b, 0f) : tintTarget;
                tint = new Color(
                    Mathf.MoveTowards(tint.r, goal.r, step),
                    Mathf.MoveTowards(tint.g, goal.g, step),
                    Mathf.MoveTowards(tint.b, goal.b, step),
                    Mathf.MoveTowards(tint.a, goal.a, step));
                if (tintTarget.a <= 0f && tint.a <= 0f) tint = tintTarget;
                tintImage.color = tint;
            }
            if (flash > 0f || flashImage.color.a > 0f)
            {
                flash = Mathf.Max(0f, flash - dt * 1.4f);
                flashImage.color = new Color(0.96f, 0.99f, 1f, flash);
            }
        }
    }
}
