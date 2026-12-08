using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방 꾸미기 (SH 12/6): 큰 장식물(장애물 그림), 벽 앞면에 거는 장식, 바닥 무늬(데칼), 중간 크기 소품, 은은한 빛.
    /// DungeonSkin이 벽·바닥 타일을 칠한 다음 부른다. 모든 자리는 방 번호로 정해서 모든 PC에서 같다. 충돌은 만들지 않는다.
    /// 방마다 테마 목록에서 일부(roomPickFraction)만 골라 써서, 같은 맵 안에서도 방마다 분위기가 달라진다.
    /// 좌표는 방 왼쪽 아래 기준 픽셀.
    /// 바닥에 녹이기 (SH 12/8, 사용자 "혼자 노는 느낌"): 그림 파일은 맵 바닥 색으로 맞추고 줄여 두었다 (Docs/Tiles/tools/prop_blend.py).
    /// 여기서는 소품을 벽·장애물·큰 장식물 옆에 모으고(넓은 바닥 한가운데에는 잘 안 놓는다), 그림 모양을 납작하게 눌러
    /// 발밑에 붙는 그림자를 깔고, 빛은 방마다 하나만 켠다.
    /// </summary>
    class RoomDressing
    {
        const int T = Room.PixelsPerUnit;
        const int OrderDecal = -31997;
        const int OrderGlow = -31996;
        /// <summary>발밑 그림자는 바닥 바로 위 (캐릭터·소품보다 항상 아래). 뒤에 선 캐릭터 발을 덮지 않는다.</summary>
        const int OrderShadow = -31995;

        readonly DungeonTheme theme;
        readonly Transform parent;
        readonly int w, h;
        readonly System.Random rng;
        readonly Func<int, int, bool> blocked;
        readonly List<Vector2> doorSpots;
        readonly Room room;
        readonly List<Vector3> taken = new List<Vector3>(); // x, y, 반지름 (픽셀)
        bool glowUsed; // 빛(밝은 것)은 방마다 하나만

        /// <summary>소품을 모을 기준 자리 (큰 장식물·중간 소품 발밑, 픽셀). 작은 소품(DungeonSkin.PlaceDecor)이 이 둘레에 모인다.</summary>
        public IReadOnlyList<Vector3> Anchors => taken;

        /// <summary>가까운 곳(반지름 r 픽셀 안)에 벽·장애물이 있는지. 소품을 벽 옆에 모으는 데 쓴다.</summary>
        public static bool NearBlocked(Func<int, int, bool> blocked, int x, int y, int r)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                if (blocked(x + Mathf.RoundToInt(Mathf.Cos(a) * r), y + Mathf.RoundToInt(Mathf.Sin(a) * r))) return true;
            }
            return false;
        }

        bool NearAnchor(int x, int y, float r)
        {
            foreach (var t in taken) if (Vector2.Distance(new Vector2(t.x, t.y), new Vector2(x, y)) < r + t.z) return true;
            return false;
        }

        readonly Material moodProps; // 분위기 조명 재질 (조명을 안 쓰는 테마면 null)

        static Sprite glowSprite, shadowSprite;

        public RoomDressing(DungeonSkin skin, DungeonTheme theme, Transform layer, int w, int h, int seed, Func<int, int, bool> blocked)
        {
            this.theme = theme;
            this.w = w;
            this.h = h;
            this.blocked = blocked;
            rng = new System.Random(seed ^ 0x6d2f);
            doorSpots = skin.DoorSpotsPx(w, h);
            room = skin.Room;
            moodProps = MoodLighting.MaterialFor(theme, false);
            parent = new GameObject("Dressing").transform;
            parent.SetParent(layer, false);
        }

        float Screens => (w * h) / (640f * 360f);

        /// <summary>목록에서 이 방이 쓸 것만 고른다 (최소 하나).</summary>
        List<T_> Pick<T_>(T_[] all)
        {
            var list = new List<T_>();
            if (all == null) return list;
            foreach (var a in all) if (a != null) list.Add(a);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int k = rng.Next(i + 1);
                (list[i], list[k]) = (list[k], list[i]);
            }
            int keep = Mathf.Clamp(Mathf.CeilToInt(list.Count * theme.roomPickFraction), 1, Mathf.Max(1, list.Count));
            if (list.Count > keep) list.RemoveRange(keep, list.Count - keep);
            return list;
        }

        Vector3 Local(float x, float y) => new Vector3((x - w / 2f) / T, (y - h / 2f) / T, 0f);

        SpriteRenderer Put(string name, Sprite sprite, float x, float y, int order, bool flip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Local(x, y);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = flip;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>방 꾸미기 그림 하나 (장식물, 벽 장식, 바닥 무늬, 소품). 분위기 조명을 받는다. 빛·그림자 그림은 Put을 바로 쓴다.</summary>
        SpriteRenderer PutArt(Sprite sprite, float x, float y, int order, bool flip)
        {
            var sr = Put(sprite.name, sprite, x, y, order, flip);
            if (moodProps != null) sr.sharedMaterial = moodProps;
            return sr;
        }

        static int OrderAt(Transform t) => Mathf.RoundToInt(-t.position.y * T);

        /// <summary>분위기 조명: 빛나는 소품 자리에 빛을 붙인다 (그림의 빛나는 부분 한가운데). x, y는 그림 발밑.</summary>
        void MoodLightAt(DungeonTheme.DressingItem item, float x, float y, bool flip)
        {
            if (item.light.a <= 0f || item.lightRadius <= 0f) return;
            float ox = item.lightOffset.x * T * (flip ? -1 : 1), oy = item.lightOffset.y * T;
            MoodLighting.AddLight(parent, Local(x + ox, y + oy), theme, item.light, item.lightRadius);
        }

        void Glow(DungeonTheme.DressingItem item, float x, float y, bool flip)
        {
            if (item.glow.a <= 0f || item.glowRadius <= 0f || glowUsed) return;
            glowUsed = true;
            if (glowSprite == null)
            {
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float dx = (i + 0.5f - S / 2f) / (S / 2f), dy = (j + 0.5f - S / 2f) / (S / 2f) / 0.6f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
                    px[j * S + i] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply();
                glowSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S / 2f);
                glowSprite.name = "DressingGlow (runtime)";
            }
            float ox = item.glowOffset.x * T * (flip ? -1 : 1), oy = item.glowOffset.y * T;
            var sr = Put("Glow", glowSprite, x + ox, y + oy, OrderGlow, false);
            sr.color = item.glow;
            sr.transform.localScale = Vector3.one * item.glowRadius;
        }

        /// <summary>
        /// 발밑 그림자 (12/9 다시, 마을과 같은 방식): 빛이 위쪽 앞에서 오므로(아트 가이드) 그림 모양을 납작하게(키 38%) 눌러
        /// 발밑에서 물건 '뒤'(화면 위쪽)로 눕힌다. 대부분 물건에 가리고 옆으로 나온 부분만 보인다.
        /// 발밑에는 그림의 바닥 윤곽 바로 아래 4줄만 어둡게 하는 접지 그림자 (ContactShadow, 12/9). 비스듬히 그려진 받침이 가로 타원 위에 떠 보이던 문제.
        /// 예전(12/8)처럼 앞(아래)으로 깔면 물건이 어두운 받침 위에 떠 보였다 (마을에서 SH 확인).
        /// BackShadows를 끄면 예전 방식 (비교용).
        /// </summary>
        void Shadow(Sprite sprite, float x, float y, bool flip)
        {
            if (!BackShadows)
            {
                Ao(x, y, sprite.rect.width * 0.5f, 60f / 255f, 0.6f, 1f);
                float sh = sprite.rect.height * ContactSquash;
                var old = Put("Shadow", sprite, x, y - sh * 0.25f, OrderShadow, flip);
                old.color = ContactColor;
                old.transform.localScale = new Vector3((sprite.rect.width + 4f) / sprite.rect.width, ContactSquash, 1f);
                return;
            }
            // 발밑: 그림의 바닥 윤곽을 따라가는 접지 그림자 (12/9 SH "마름모 꼴 소품이 떠 보인다"). 못 만들면 예전 가로 타원.
            var contact = ContactShadow.For(sprite);
            if (contact != null) Put("Contact", contact, x, y, OrderShadow, flip).color = new Color(1f, 1f, 1f, ContactAlpha);
            else Ao(x, y, sprite.rect.width * BaseWidth, BaseAlpha, BaseHeightPx / 12f, 2f);
            var sr = Put("Shadow", sprite, x + CastOffsetPx, y, OrderShadow, flip);
            sr.color = CastColor;
            sr.transform.localScale = new Vector3(1f, CastSquash, 1f);
        }

        /// <summary>true = 뒤로 눕는 그림자 (기본), false = 12/8 앞쪽 그림자. 방을 만들 때 읽는다.</summary>
        public static bool BackShadows = true;

        const float ContactSquash = 0.28f;
        static readonly Color ContactColor = new Color(1f / 255f, 4f / 255f, 33f / 255f, 0.55f);
        const float CastSquash = 0.38f;
        const float CastOffsetPx = 3f;
        static readonly Color CastColor = new Color(1f / 255f, 4f / 255f, 33f / 255f, 0.34f);
        const float BaseWidth = 0.84f;
        const float BaseHeightPx = 6f;
        const float BaseAlpha = 0.45f;
        /// <summary>바닥 윤곽 그림자 진하기 (ContactShadow 그림 알파에 곱한다). 마름모 받침은 V자, 정면 그림은 가로 띠로 붙는다.</summary>
        const float ContactAlpha = 0.45f;

        /// <summary>발밑 타원. below = 타원 아래 끝이 발밑보다 몇 px 아래인지, alpha = 진하기, yScale = 12px 기준 키 배율.</summary>
        void Ao(float x, float y, float width, float alpha, float yScale, float below)
        {
            if (shadowSprite == null)
            {
                const int W = 32, H = 12;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[W * H];
                for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float dx = (i + 0.5f - W / 2f) / (W / 2f), dy = (j + 0.5f - H / 2f) / (H / 2f);
                    px[j * W + i] = new Color32(6, 6, 29, (byte)(dx * dx + dy * dy <= 1f ? 255 : 0)); // 진하기는 color 알파로
                }
                tex.SetPixels32(px);
                tex.Apply();
                shadowSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), T);
                shadowSprite.name = "DressingShadow (runtime)";
            }
            var sr = Put("Ao", shadowSprite, x, y - below, OrderShadow, false);
            sr.color = new Color(1f, 1f, 1f, alpha);
            sr.transform.localScale = new Vector3(width / 32f, yScale, 1f);
        }

        bool NearDoor(float x, float y)
        {
            foreach (var d in doorSpots) if (Vector2.Distance(d, new Vector2(x, y)) < 3.5f * T) return true;
            return false;
        }

        bool Overlaps(float x, float y, float r)
        {
            foreach (var t in taken) if (new Vector2(t.x - x, t.y - y).magnitude < t.z + r) return true;
            return false;
        }

        /// <summary>발밑 x, y에 너비 sw, 키 sh인 그림을 놓을 수 있는지 (발 둘레가 바닥, 머리가 벽 앞면에 안 걸림).</summary>
        bool FitsFloor(int x, int y, int sw, int sh)
        {
            int half = sw / 2;
            return !blocked(x, y) && !blocked(x - half, y) && !blocked(x + half, y)
                && !blocked(x, y - T / 2) && !blocked(x - half, y + sh / 2) && !blocked(x + half, y + sh / 2)
                && !blocked(x, y + Mathf.Max(T, sh + T / 2));
        }

        /// <summary>장애물 일부를 큰 장식물 그림으로 그린다 (벽 타일은 DungeonSkin이 이미 비워 둠).</summary>
        public void Landmarks(IReadOnlyList<Room.ObstaclePx> obstacles, HashSet<int> which)
        {
            if (which.Count == 0) return;
            var items = Pick(theme.landmarks);
            if (items.Count == 0) return;
            int n = 0;
            foreach (int idx in which)
            {
                var o = obstacles[idx];
                var item = items[n++ % items.Count];
                if (item.sprite == null) continue;
                float x = w / 2f + o.x + o.width / 2f, y = h / 2f + o.y;
                bool flip = rng.Next(2) == 0;
                var sr = PutArt(item.sprite, x, y - 2, 0, flip);
                sr.sortingOrder = OrderAt(sr.transform);
                Shadow(item.sprite, x, y - 2, flip);
                if (room != null) room.FitObstacleCollider(o, item.sprite.rect.width); // 그림 옆 안 보이는 벽 없애기
                Glow(item, x, y, flip);
                MoodLightAt(item, x, y - 2, flip);
                taken.Add(new Vector3(x, y + o.height / 2f, Mathf.Max(o.width, o.height) * 0.6f));
            }
        }

        /// <summary>위쪽 벽 앞면에 장식을 건다. 그림 아래 끝이 벽 앞면 아래 끝에 온다.</summary>
        public void WallHangings(int nx, int ny, string[,] cellKey)
        {
            var items = Pick(theme.wallHangings);
            if (items.Count == 0 || theme.wallHangingsPerScreen <= 0f) return;
            var spots = new List<int>();
            for (int j = 0; j < ny - 1; j++)
            for (int i = 0; i < nx; i++)
            {
                // 두꺼운 벽(위로 벽이 이어지는 곳)의 앞면 맨 아래 칸만. 장애물 앞면에는 걸지 않는다.
                if (cellKey[i, j] != "ttll" || cellKey[i, j + 1] != "uutt") continue;
                string above2 = j + 2 < ny ? cellKey[i, j + 2] : null;
                if (above2 != null && above2.IndexOf('l') >= 0) continue;
                spots.Add(j * nx + i);
            }
            int count = Mathf.RoundToInt(theme.wallHangingsPerScreen * w / 640f);
            var used = new List<int>();
            for (int tries = 0; used.Count < count && tries < count * 20 && spots.Count > 0; tries++)
            {
                int s = spots[rng.Next(spots.Count)];
                int i = s % nx, j = s / nx;
                bool close = false;
                foreach (int u in used) if (u / nx == j && Mathf.Abs(u % nx - i) < 3) { close = true; break; }
                if (close) continue;
                var item = items[rng.Next(items.Count)];
                if (item.sprite == null) continue;
                float x = T * i;                                   // 칸 가운데 (칸 왼쪽 = -16 + 32i)
                float y = -T / 2 + T * j + theme.wallShadowLiftPx; // 벽 앞면 아래 끝
                // 층 배치 방은 위로 반 칸만 칠하니, 그림 머리가 그 위로 나가지 않게
                if (y + item.sprite.rect.height > -T / 2 + T * ny) continue;
                bool flip = rng.Next(2) == 0;
                var sr = PutArt(item.sprite, x, y, 0, flip);
                sr.sortingOrder = OrderAt(sr.transform);
                Glow(item, x, y, flip);
                MoodLightAt(item, x, y, flip);
                used.Add(s);
            }
        }

        /// <summary>바닥 무늬 (룬, 꽃잎, 돌길). 납작해서 소품·캐릭터보다 아래, 바닥 무늬보다 위에 그린다.</summary>
        public void Decals()
        {
            var items = Pick(theme.decals);
            if (items.Count == 0 || theme.decalsPerScreen <= 0f) return;
            int count = Mathf.RoundToInt(theme.decalsPerScreen * Screens);
            for (int n = 0, tries = 0; n < count && tries < count * 30; tries++)
            {
                var sp = items[rng.Next(items.Count)];
                int sw = Mathf.CeilToInt(sp.rect.width), sh = Mathf.CeilToInt(sp.rect.height);
                int x = rng.Next(T + sw / 2, w - T - sw / 2), y = rng.Next(T + sh / 2, h - T - sh / 2);
                int hw = sw / 2 - 4, hh = sh / 2 - 4;
                if (blocked(x - hw, y - hh) || blocked(x + hw, y - hh) || blocked(x - hw, y + hh) || blocked(x + hw, y + hh) || blocked(x, y)) continue;
                if (NearDoor(x, y) || Overlaps(x, y, sw * 0.5f)) continue;
                PutArt(sp, x, y, OrderDecal, rng.Next(2) == 0);
                taken.Add(new Vector3(x, y, sw * 0.4f));
                n++;
            }
        }

        /// <summary>중간 크기 소품 (덤불, 바위, 그루터기...). 발밑 그림자와 빛.</summary>
        public void MidProps()
        {
            var items = Pick(theme.midProps);
            if (items.Count == 0 || theme.midPropsPerScreen <= 0f) return;
            int count = Mathf.RoundToInt(theme.midPropsPerScreen * Screens);
            for (int n = 0, tries = 0; n < count && tries < count * 80; tries++)
            {
                var item = items[rng.Next(items.Count)];
                if (item.sprite == null) continue;
                int sw = Mathf.CeilToInt(item.sprite.rect.width), sh = Mathf.CeilToInt(item.sprite.rect.height);
                int x = rng.Next(T, w - T), y = rng.Next(T, h - T);
                if (!FitsFloor(x, y, sw, sh) || NearDoor(x, y) || Overlaps(x, y, sw * 0.6f)) continue;
                // 모으기: 벽·장애물(1.5칸 안)이나 이미 놓은 소품 옆이 아니면 대부분 버린다 (넓은 바닥 한가운데에 혼자 서지 않게)
                bool anchored = NearBlocked(blocked, x, y, T * 3 / 2) || NearAnchor(x, y, sw * 0.9f);
                if (!anchored && rng.NextDouble() < 0.9) continue;
                bool flip = rng.Next(2) == 0;
                var sr = PutArt(item.sprite, x, y, 0, flip);
                sr.sortingOrder = OrderAt(sr.transform);
                Shadow(item.sprite, x, y, flip);
                Glow(item, x, y, flip);
                MoodLightAt(item, x, y, flip);
                taken.Add(new Vector3(x, y, sw * 0.6f));
                n++;
            }
        }
    }
}
