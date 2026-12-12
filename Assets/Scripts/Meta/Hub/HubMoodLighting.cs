using System.Collections.Generic;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을 밤 조명 (SH 12/9: "pixelcore 노멀맵 조명을 마을에 깔아 보자, 던전이 아니니 분위기 있게").
    /// 던전 분위기 조명(MoodLighting + MoodLit 셰이더, 그림 밝기로 요철을 재는 노멀)을 그대로 쓰되, 마을은 더 어둡고 빛 색이 더 진하다.
    /// - 바닥 타일과 소품에만 MoodLit 재질을 입힌다. 플레이어, 마을 주민, 현자·상인 NPC는 원래 밝기 그대로다.
    /// - 등불·모닥불·분수·포털·창문 자리에 빛(MoodLight)을 붙인다. 자리는 그림의 빛나는 픽셀 가운데를 미리 재 둔 값이다
    ///   (Docs/Tiles/tools/hub_light_mock.py로 같은 계산을 해서 미리보기를 만든다).
    /// - 소품 그림자는 뒤(화면 위쪽)로 눕히고, 발밑에는 그림의 바닥 윤곽을 따라가는 접지 그림자를 깐다 (ContactShadow). 풀밭에 선 소품은 밑선에 풀잎을 세운다. 가는 소품과 사람은 발밑 타원만.
    /// - 풀밭 덧칠(Grid/GroundPaint)에도 같은 조명 재질을 입힌다.
    /// - 던전은 같은 Hub 씬 안 다른 자리에 만들어진다. 그래서 카메라가 마을 땅(HubVillage.Bounds) 안에 있을 때만 마을 값(밝기 한계, 더하는 빛)을 쓰고,
    ///   밖(던전)에서는 던전 기본값으로 돌린다. 씬이 바뀌어도 기본값으로 되돌린다.
    /// - 아침 (12/12 NK "엔딩 후 마을이 아침으로 밝아지는 것"): 진짜 엔딩을 본 세이브는 마을이 아침이다 (바탕 빛이 밝고 따뜻해지고 등불이 약해진다).
    ///   그 전에는 블랙홀을 2·3·4번째 깰 때마다 새벽빛이 조금씩 돈다 (이야기: 깰 때마다 풀려난 별이 돌아와 하늘이 밝아진다). 밝기는 마을이 보일 때 천천히 바뀐다.
    /// 수치는 모두 TEMP (미리보기로 고른 값, 플레이로 다듬는다).
    /// </summary>
    [DefaultExecutionOrder(150)] // MoodLighting(200)이 값을 셰이더로 넘기기 전에 마을/던전 값을 고른다
    public class HubMoodLighting : MonoBehaviour
    {
        // ---- 세기 (TEMP) ----
        static readonly Color Ambient = new Color(0.46f, 0.50f, 0.74f, 1f); // 밤 남색 바탕 (던전 1맵은 0.57/0.60/0.72)
        const float Cap = 1.45f;      // 빛이 겹친 곳의 밝기 한계 (던전 1.28)
        const float AddGlow = 0.075f; // 빛 둘레에 등불 색을 더하는 양 (던전 0)
        static readonly Vector2 Emissive = new Vector2(0.78f, 0.95f); // 이 밝기 위 픽셀(창문 불빛, 분수, 포털)은 어두워지지 않는다
        const float EmissiveSaturation = 0.40f;

        // ---- 아침 (TEMP) ----
        // 마을 그림이 밤 색으로 그려져 있어서 (어두운 청록 풀밭, 보랏빛 돌바닥) 배수 1로는 여전히 밤처럼 보인다.
        // 아침은 1보다 크게 곱하고 붉은 쪽을 더 올려서 따뜻한 햇빛 색으로 만든다. 흰색으로 날아가는 것은 셰이더가 막는다.
        static readonly Color DawnAmbient = new Color(1.00f, 0.80f, 0.92f, 1f);    // 해 뜨기 직전 (낮 정도 0.5): 분홍빛 도는 보라
        static readonly Color MorningAmbient = new Color(1.70f, 1.46f, 1.05f, 1f); // 아침 (낮 정도 1)
        const float MorningCap = 1.80f;
        const float MorningGlow = 0.012f;
        const float MorningLights = 0.22f;  // 아침에 남는 등불 세기 (밤의 몇 배)
        const float SunriseSeconds = 10f;   // 밤 → 아침이 다 바뀌는 데 걸리는 시간
        /// <summary>블랙홀을 한 번 더 깰 때마다 오르는 낮 정도 (2·3·4번째). 진짜 엔딩 전에는 여기까지만 밝아진다.</summary>
        const float DawnStep = 0.12f;
        public const float DawnBeforeMorning = DawnStep * 3f;

        /// <summary>시험용 (F1 창): 0 이상이면 세이브와 상관없이 이 낮 정도로 맞춘다 (0 = 밤, 1 = 아침). 음수 = 세이브대로.</summary>
        public static float DayOverride = -1f;

        /// <summary>지금 세이브가 가리키는 낮 정도 (0 = 밤 … 1 = 아침).</summary>
        public static float DayTarget
        {
            get
            {
                if (DayOverride >= 0f) return Mathf.Clamp01(DayOverride);
                var d = MetaSave.Data;
                if (d.sawTrueEnding) return 1f;
                return Mathf.Clamp(d.clears - 1, 0, 3) * DawnStep;
            }
        }

        /// <summary>지금 보이는 낮 정도.</summary>
        public static float Day => instance != null ? instance.day : 0f;

        /// <summary>낮 정도를 level 아래로 되돌린다 (해 뜨는 모습을 처음부터 보여 주려고 이야기 쪽에서 부른다).</summary>
        public static void Rewind(float level)
        {
            if (instance == null || !instance.started) { pendingRewind = level; return; } // 아직 준비 전이면 Start에서 반영한다
            if (!instance.lit || instance.day <= level) return;
            instance.day = level;
            instance.ApplyDay();
        }

        static float pendingRewind = -1f;
        bool started;
        float day;
        float appliedDay = -1f;
        Material tilesMat, propsMat;
        readonly List<(MoodLight light, Vector3 baseColor)> lights = new List<(MoodLight, Vector3)>();

        const int OrderShadow = -31995; // 바닥(-32000) 위, 바닥 장식(-31990)·소품 아래
        /// 그림자 (12/9 다시): 빛이 위쪽 앞에서 오므로(아트 가이드) 그림자는 물건 '뒤'(화면 위쪽)로 눕는다.
        /// 예전처럼 앞(아래)으로 깔면 건물이 어두운 받침 위에 떠 보였다. 뒤로 누운 그림자는 대부분 물건에 가리고
        /// 지붕·나뭇잎처럼 옆으로 나온 부분만 옆에 보인다. 발밑에는 넓고 얇은 접지 타원을 깐다.
        const float CastSquash = 0.38f;
        const float CastOffsetPx = 3f;
        static readonly Color CastColor = new Color(1f / 255f, 4f / 255f, 33f / 255f, 0.34f);
        const float BaseWidth = 0.84f;  // 접지 타원 폭 = 그림 폭 × 이것 (바닥 윤곽 그림자를 못 만들 때만)
        const float BaseHeightPx = 6f;
        const float BaseAlpha = 0.36f;
        /// 바닥 윤곽 그림자 (12/9 SH "마름모 꼴 소품이 떠 보인다"): 가로 타원 대신 그림의 바닥 윤곽 바로 아래 4줄에만 깐다 (ContactShadow).
        /// 비스듬히 그려진 소품(상자, 꽃밭, 벤치...)은 V자로, 정면 소품은 가로 띠로 땅에 붙는다.
        const float ContactAlpha = 0.40f;
        /// 풀밭에 선 소품은 바닥 윤곽 위에 풀잎(2~4px)을 세워 딱딱한 밑선을 덮는다. 색은 풀밭 타일에서 고른다.
        const float TuftChance = 0.42f;

        struct LightSpec
        {
            public Vector2 offset;  // 소품 발밑에서 빛까지 (유닛, 배율 1 기준)
            public Vector3 color;   // 색 × 세기 (sRGB 배수)
            public float radius, height;
        }

        static LightSpec L(float x, float y, float r, float g, float b, float radius, float height) =>
            new LightSpec { offset = new Vector2(x, y), color = new Vector3(r, g, b), radius = radius, height = height };

        static readonly Dictionary<string, LightSpec> Lights = new Dictionary<string, LightSpec>
        {
            { "Hub_Lamp", L(-0.05f, 1.34f, 1.30f, 1.01f, 0.62f, 4.4f, 1.2f) },
            { "Hub_LanternString", L(0.05f, 0.78f, 0.95f, 0.74f, 0.46f, 3.4f, 1.0f) },
            { "Hub_Campfire", L(0.02f, 0.77f, 2.00f, 1.10f, 0.50f, 5.6f, 0.6f) },
            { "Hub_Fountain", L(0.00f, 1.02f, 0.40f, 0.80f, 1.00f, 4.2f, 0.8f) },
            { "Hub_Portal", L(0.00f, 1.67f, 1.01f, 0.59f, 1.40f, 5.8f, 1.0f) },
            { "Hub_ShopStall", L(-0.08f, 1.34f, 0.85f, 0.61f, 0.36f, 3.4f, 1.0f) },
            { "Hub_House2", L(0.22f, 1.50f, 0.85f, 0.61f, 0.36f, 2.8f, 0.8f) },
            { "Hub_House4", L(-0.01f, 1.34f, 0.85f, 0.61f, 0.36f, 3.0f, 0.8f) },
            { "Hub_MushroomHouse", L(0.18f, 1.57f, 0.85f, 0.61f, 0.36f, 3.0f, 0.8f) },
            { "Hub_Cottage", L(0.02f, 1.49f, 0.60f, 0.43f, 0.25f, 2.6f, 0.8f) },
            { "Hub_House3", L(0.02f, 1.09f, 0.60f, 0.43f, 0.25f, 2.6f, 0.8f) },
            { "Hub_Observatory", L(0.24f, 3.22f, 0.42f, 0.52f, 0.70f, 3.6f, 1.0f) },
            { "Hub_StallFruit", L(-0.20f, 0.85f, 0.50f, 0.36f, 0.21f, 2.4f, 0.9f) },
            { "Hub_StallCloth", L(0.07f, 0.96f, 0.50f, 0.36f, 0.21f, 2.4f, 0.9f) },
            { "Hub_Crystals", L(0.00f, 0.64f, 0.30f, 0.36f, 0.55f, 2.2f, 0.6f) },
            { "Hub_Sapling", L(0.03f, 1.02f, 0.18f, 0.34f, 0.40f, 1.8f, 0.6f) },
            { "Hub_StarTree", L(0.09f, 1.11f, 0.35f, 0.30f, 0.19f, 2.2f, 0.8f) },
        };

        /// <summary>그림자를 깔지 않는 소품 (바닥에 붙은 그림, 납작한 것).</summary>
        /// 줄등·빨랫줄·울타리는 기둥 사이 줄까지 납작하게 눌려 바닥에 떠 있는 띠처럼 보여서 뺐다 (12/9 SH "그림자가 어색한 것").
        static readonly HashSet<string> NoShadow = new HashSet<string> { "Hub_Flowers", "Hub_Bridge", "Hub_Reeds", "Hub_Boat" };

        /// <summary>
        /// 가는 물건: 그림 모양 그림자 대신 발밑(기둥 밑)에 작은 타원만 깐다. 값 = 기둥들의 x 자리(px, 그림 가운데 기준), 타원 폭(px).
        /// 그림 전체를 눌러 만든 그림자는 옆으로 나온 등불 머리, 공중에 걸린 옷·줄이 땅에 따로 찍혀 어색했다 (12/9 PC 확인).
        /// </summary>
        static readonly Dictionary<string, (float[] posts, float width)> ThinShadow = new Dictionary<string, (float[], float)>
        {
            { "Hub_Lamp", (new[] { -1f }, 16f) },
            { "Hub_Banner", (new[] { -1f }, 12f) },
            { "Hub_Mailbox", (new[] { -4f }, 14f) },
            { "Hub_Signpost", (new[] { 0f }, 14f) },
            { "Hub_Sapling", (new[] { 0f }, 12f) },
            { "Hub_LanternString", (new[] { -30f, 30f }, 10f) },
            { "Hub_Laundry", (new[] { -37f, 37f }, 10f) },
        };
        const float ThinShadowAlpha = 0.42f;
        /// <summary>현자·상인·걷는 주민 발밑 타원 (소품만 그림자가 있으면 사람만 떠 보여서).</summary>
        const float PersonShadowWidth = 20f;

        /// <summary>바닥에 놓인 납작한 빛(불, 물, 포털 받침): 그림 속 빛 자리의 절반 높이가 바닥 위치. 나머지(등불, 창문, 노점)는 높이 달린 빛이라 발밑 바로 앞 바닥을 밝힌다.</summary>
        static readonly HashSet<string> FlatLight = new HashSet<string> { "Hub_Campfire", "Hub_Fountain", "Hub_Portal", "Hub_Crystals" };
        /// <summary>높이 달린 빛이 밝히는 바닥 자리: 발밑에서 위로 이만큼 (유닛). 그림 속 빛 자리에 두면 빛 웅덩이가 물건 뒤(위쪽 풀밭)에 생겨서 어색했다.</summary>
        const float HungLightGroundY = 0.25f;

        DungeonTheme theme;
        bool lit;
        Tilemap groundMap;
        TileBase grassTile;   // 마을에서 가장 많이 깔린 타일 = 풀밭
        bool tuftColors;
        Color32 tuftDark, tuftMid, tuftLight;
        Sprite aoSprite;
        readonly List<(MoodLight light, Vector3 baseColor)> flicker = new List<(MoodLight, Vector3)>();

        void Awake() => instance = this;

        void Start()
        {
            foreach (var t in pendingPeople) if (t != null) FootShadow(t, PersonShadowWidth, 0f);
            pendingPeople.Clear();
            started = true;
            float rewind = pendingRewind;
            pendingRewind = -1f;

            theme = ScriptableObject.CreateInstance<DungeonTheme>();
            theme.name = "Hub (runtime)";
            theme.moodLighting = true;
            theme.moodAmbient = Ambient;
            theme.moodLightTint = Color.white;
            theme.moodEmissive = Emissive;
            theme.moodEmissiveSaturation = EmissiveSaturation;

            tilesMat = MoodLighting.MaterialFor(theme, true);
            propsMat = MoodLighting.MaterialFor(theme, false);
            if (tilesMat == null || propsMat == null) return; // 셰이더가 없으면 조명 없이 예전 그대로
            lit = true;
            day = DayTarget;
            if (rewind >= 0f) day = Mathf.Min(day, rewind);
            ApplyDay();

            var grid = GameObject.Find("Grid"); // 마을 바닥만 (던전 방 타일맵은 자기 테마 재질을 쓴다)
            if (grid != null)
                foreach (var tr in grid.GetComponentsInChildren<TilemapRenderer>())
                    tr.sharedMaterial = tilesMat;
            FindGrass(grid);
            var paint = grid != null ? grid.transform.Find("GroundPaint") : null; // 풀밭 덧칠 (한 장 그림)
            if (paint != null && paint.TryGetComponent<SpriteRenderer>(out var paintSr)) paintSr.sharedMaterial = propsMat;

            var props = GameObject.Find("Props");
            if (props == null) return;
            BuildProps(props, propsMat);
            ApplyDay(true); // 방금 붙인 등불에도 낮 정도를 먹인다
        }

        void BuildProps(GameObject props, Material propsMat)
        {
            foreach (Transform child in props.transform)
            {
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                string file = child.name;
                if (file.StartsWith("Hub_NPC_")) // 사람은 원래 밝기, 발밑 타원만
                {
                    FootShadow(child, PersonShadowWidth, 0f);
                    continue;
                }
                sr.sharedMaterial = propsMat;
                bool decal = sr.sortingOrder <= -31990;
                if (ThinShadow.TryGetValue(file, out var thin))
                {
                    foreach (float x in thin.posts) FootShadow(child, thin.width, sr.flipX ? -x : x);
                }
                else if (!decal && !NoShadow.Contains(file))
                {
                    Shadow(child, sr);
                    Tufts(child, sr, propsMat);
                }
                if (Lights.TryGetValue(file, out var spec)) AddLight(child, sr, file, spec);
            }
        }

        void AddLight(Transform prop, SpriteRenderer sr, string file, LightSpec spec)
        {
            // 탑뷰에서 그림 속 높이(y)는 '바닥에서 뜬 높이'라서, 빛 웅덩이는 그 아래 바닥(발밑 근처)에 두고 높이는 height로 준다.
            Vector2 off = spec.offset;
            float height = spec.height;
            if (FlatLight.Contains(file)) off.y *= 0.5f;
            else
            {
                height = Mathf.Max(spec.height, off.y);
                off.y = HungLightGroundY;
            }
            if (sr.flipX) off.x = -off.x;
            float scale = prop.lossyScale.y;
            var go = new GameObject("MoodLight");
            go.transform.SetParent(transform, false);
            go.transform.position = prop.position + (Vector3)(off * scale);
            var l = go.AddComponent<MoodLight>();
            l.color = spec.color;
            l.radius = spec.radius;
            l.height = height * scale;
            lights.Add((l, spec.color));
            if (file == "Hub_Campfire") flicker.Add((l, spec.color));
        }

        /// <summary>뒤로 눕는 그림자 + 발밑 접지 타원.</summary>
        void Shadow(Transform prop, SpriteRenderer sr)
        {
            var sprite = sr.sprite;
            float ppu = sprite.pixelsPerUnit;
            float w = sprite.rect.width;
            float scale = prop.lossyScale.y;
            Vector3 foot = prop.position;

            // 그림 모양을 납작하게 눌러 발밑에서 위(뒤)로 깐다. 기준점이 발밑이라 y 배율만 줄이면 발밑에 붙는다.
            var s = new GameObject("Shadow").AddComponent<SpriteRenderer>();
            s.transform.SetParent(transform, false);
            s.sprite = sprite;
            s.flipX = sr.flipX;
            s.color = CastColor;
            s.sortingOrder = OrderShadow;
            s.transform.position = foot + new Vector3(CastOffsetPx / ppu * scale, 0f, 0f);
            s.transform.localScale = new Vector3(scale, CastSquash * scale, 1f);

            // 바닥 윤곽 그림자 (그림과 기준점이 같아서 같은 자리·배율·flipX로 놓으면 겹친다)
            var contact = ContactShadow.For(sprite);
            if (contact != null)
            {
                var c = new GameObject("Contact").AddComponent<SpriteRenderer>();
                c.transform.SetParent(transform, false);
                c.sprite = contact;
                c.flipX = sr.flipX;
                c.color = new Color(1f, 1f, 1f, ContactAlpha);
                c.sortingOrder = OrderShadow;
                c.transform.position = foot;
                c.transform.localScale = new Vector3(scale, scale, 1f);
                return;
            }

            var ao = new GameObject("Ao").AddComponent<SpriteRenderer>();
            ao.transform.SetParent(transform, false);
            ao.sprite = AoSprite();
            ao.color = new Color(1f, 1f, 1f, BaseAlpha);
            ao.sortingOrder = OrderShadow;
            // 타원 아래 끝이 발밑보다 2px 아래 (앞으로 살짝만 보이게)
            ao.transform.position = foot + new Vector3(0f, -2f / ppu, 0f);
            ao.transform.localScale = new Vector3(w * BaseWidth * scale / 32f, BaseHeightPx / 12f, 1f);
        }

        /// <summary>풀밭 타일과 풀잎 색을 찾는다 (가장 많이 깔린 타일 = 풀밭).</summary>
        void FindGrass(GameObject grid)
        {
            var t = grid != null ? grid.transform.Find("Ground") : null;
            if (t == null || !t.TryGetComponent(out groundMap)) return;
            var count = new Dictionary<TileBase, int>();
            var bounds = groundMap.cellBounds;
            foreach (var pos in bounds.allPositionsWithin)
            {
                var tile = groundMap.GetTile(pos);
                if (tile == null) continue;
                count.TryGetValue(tile, out int n);
                count[tile] = n + 1;
            }
            int best = 0;
            foreach (var kv in count) if (kv.Value > best) { best = kv.Value; grassTile = kv.Key; }
            var sprite = (grassTile as Tile)?.sprite;
            tuftColors = sprite != null && ContactShadow.GroundColors(sprite, out tuftDark, out tuftMid, out tuftLight);
        }

        /// <summary>풀밭에 선 소품의 바닥 윤곽 위에 풀잎을 세운다 (소품 바로 앞에 그린다).</summary>
        void Tufts(Transform prop, SpriteRenderer sr, Material mat)
        {
            if (!tuftColors || groundMap == null) return;
            var cell = groundMap.WorldToCell(prop.position + new Vector3(0f, 0.05f, 0f));
            if (groundMap.GetTile(cell) != grassTile) return; // 길·광장·밭·물가에는 풀을 세우지 않는다
            int seed = Mathf.RoundToInt(prop.position.x * 31f) ^ Mathf.RoundToInt(prop.position.y * 17f) * 7919;
            var sprite = ContactShadow.Tufts(sr.sprite, tuftDark, tuftMid, tuftLight, seed, TuftChance);
            if (sprite == null) return;
            var t = new GameObject("Tufts").AddComponent<SpriteRenderer>();
            t.transform.SetParent(prop, false);
            t.sprite = sprite;
            t.flipX = sr.flipX;
            t.sharedMaterial = mat;
            t.sortingOrder = sr.sortingOrder + 1;
        }

        /// <summary>발밑 타원 하나. parent를 따라 움직인다 (걷는 주민에게도 쓴다). xPx = 발밑에서 옆으로 (px).</summary>
        void FootShadow(Transform parent, float widthPx, float xPx)
        {
            var sr = new GameObject("FootShadow").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            float s = parent.lossyScale.y;
            sr.transform.localPosition = new Vector3(xPx / 32f, -1.5f / 32f / s, 0f);
            sr.transform.localScale = new Vector3(widthPx / 32f / s, 0.55f / s, 1f);
            sr.sprite = AoSprite();
            sr.color = new Color(1f, 1f, 1f, ThinShadowAlpha);
            sr.sortingOrder = OrderShadow;
        }

        /// <summary>걷는 주민(HubVillagers)이 자기 몸을 만들 때 부른다.</summary>
        public static void AddPersonShadow(Transform walkerRoot)
        {
            if (instance != null) instance.FootShadow(walkerRoot, PersonShadowWidth, 0f);
            else pendingPeople.Add(walkerRoot);
        }

        static HubMoodLighting instance;
        static readonly List<Transform> pendingPeople = new List<Transform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            pendingPeople.Clear();
            DayOverride = -1f;
            pendingRewind = -1f;
        }

        static readonly int AmbientId = Shader.PropertyToID("_Ambient");

        /// <summary>낮 정도에 따른 등불 세기 (밤 1 → 아침 MorningLights).</summary>
        float LightScale => Mathf.Lerp(1f, MorningLights, day);

        /// <summary>낮 정도(day)를 바탕 빛과 등불 세기에 먹인다.</summary>
        void ApplyDay(bool force = false)
        {
            if (!lit || (!force && Mathf.Approximately(day, appliedDay))) return;
            appliedDay = day;
            Color ambient = day < 0.5f ? Color.Lerp(Ambient, DawnAmbient, day * 2f) : Color.Lerp(DawnAmbient, MorningAmbient, (day - 0.5f) * 2f);
            ambient.a = 1f;
            theme.moodAmbient = ambient; // 에디터에서는 MoodLighting이 매 프레임 테마 값을 재질에 다시 넣는다
            var v = (Vector4)ambient;
            tilesMat.SetVector(AmbientId, v);
            propsMat.SetVector(AmbientId, v);
            float scale = LightScale;
            foreach (var (l, c) in lights)
                if (l != null) l.color = c * scale;
        }

        Sprite AoSprite()
        {
            if (aoSprite != null) return aoSprite;
            const int W = 32, H = 12;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                float dx = (i + 0.5f - W / 2f) / (W / 2f), dy = (j + 0.5f - H / 2f) / (H / 2f);
                px[j * W + i] = new Color32(6, 6, 29, (byte)(dx * dx + dy * dy <= 1f ? 255 : 0)); // 진하기는 SpriteRenderer.color 알파로
            }
            tex.SetPixels32(px);
            tex.Apply();
            aoSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 32f);
            aoSprite.name = "HubShadow (runtime)";
            return aoSprite;
        }

        void LateUpdate()
        {
            // 카메라가 마을 땅 위에 있을 때만 마을 값. 던전(같은 씬 다른 자리)에서는 던전 기본값.
            if (!lit) return;
            var cam = UnityEngine.Camera.main;
            var village = HubVillage.Instance;
            bool inHub = cam != null && village != null && village.Bounds.Contains((Vector2)cam.transform.position);
            MoodLighting.Cap = inHub ? Mathf.Lerp(Cap, MorningCap, day) : MoodLighting.DefaultCap;
            MoodLighting.AddGlow = inHub ? Mathf.Lerp(AddGlow, MorningGlow, day) : 0f;

            // 낮 정도는 마을이 보이고 다른 창(컷신, 판 결과, 제단)이 없을 때만 천천히 따라간다. 그래야 해 뜨는 모습을 놓치지 않는다.
            float target = DayTarget;
            if (Mathf.Approximately(day, target)) return;
            if (DayOverride < 0f && (!inHub || AstralKin.Story.StoryView.Blocking || MetaView.IsOpen)) return;
            day = Mathf.MoveTowards(day, target, Time.unscaledDeltaTime / (DayOverride >= 0f ? 2.5f : SunriseSeconds));
            ApplyDay();
        }

        void Update()
        {
            // 모닥불만 일렁인다 (두 박자를 섞어 불규칙하게, ±12%)
            float t = Time.time;
            float scale = lit ? LightScale : 1f;
            foreach (var (l, c) in flicker)
                if (l != null) l.color = c * (scale * (1f + 0.08f * Mathf.Sin(t * 9.1f) + 0.04f * Mathf.Sin(t * 23.7f + 1.3f)));
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            MoodLighting.Cap = MoodLighting.DefaultCap;
            MoodLighting.AddGlow = 0f;
            if (theme != null) Destroy(theme);
        }
    }
}
