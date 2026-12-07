using UnityEngine;
using UnityEngine.Rendering;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 캐릭터가 잘 보이게 하는 표시를 붙인다 (기획: 플레이어가 잘 보이게 하는 방법 5~7번).
    /// - 5번 가려질 때 실루엣: SilhouetteOccluder가 붙은 벽·큰 소품·보스 뒤에 들어가면, 가려진 부분만 플레이어 색 단색으로 보여 준다.
    /// - 6번 림라이트: 캐릭터 윗가장자리에 1px 밝은 선을 셰이더로 얹는다. 블랙홀 맵은 꼭 켜고(RimLightRequiredByMap), 다른 맵은 옵션(RimLightOption)이다.
    /// - 7번 쓰러진 동료 표시: DownedIndicator가 맡는다. 여기서 같이 붙인다.
    /// - 발밑 고리: 플레이어 색 2px 타원 고리(바깥 1px 밝은 줄, 안쪽 1px 남색)를 발밑 바닥에 깐다.
    ///   발을 감싸 보이게 뒤 절반은 몸 아래, 앞 절반은 몸 위에 그린다. 쓰러지면(쓰러짐 고리가 대신 보인다) 끈다.
    /// PlayerNetwork가 Awake에서 자동으로 붙이므로 플레이어 프리팹은 고치지 않는다.
    ///
    /// 실루엣은 스텐실로 "가려진 픽셀"만 고른다.
    /// 1) 플레이어 그림을 색 없이 한 번 더 그려서 자기 자리 비트(1, 2, 4, 8)를 켜고 가려짐 비트(128)를 끈다.
    /// 2) 가리는 물체(SilhouetteOccluder)도 색 없이 한 번 더 그리는데, 플레이어 비트가 켜진 픽셀에만 가려짐 비트를 켠다.
    ///    그림은 뒤에서 앞 순서로 그려지므로, 플레이어보다 앞에 있는 물체만 이 비트를 켤 수 있다.
    /// 3) 맨 위에서 "내 자리 비트 + 가려짐 비트"가 둘 다 켜진 픽셀에만 실루엣을 칠한다.
    /// 알아 둘 점: 스프라이트 마스크(SpriteMask)도 스텐실을 쓰므로, 나중에 마스크를 쓰게 되면 비트가 겹치지 않는지 확인해야 한다.
    /// </summary>
    [DefaultExecutionOrder(10000)] // YSort·피격 점멸·애니메이터가 이번 프레임 값을 정한 뒤에 따라 한다
    public class PlayerVisibility : MonoBehaviour
    {
        /// <summary>실루엣을 켤지 정한다 (옵션 화면이 생기면 SH 쪽에서 연결한다).</summary>
        public static bool SilhouetteEnabled = true;
        /// <summary>림라이트 옵션이다. 기본은 끔 (12/4 SH: 64px에서 머리 위에 흰 점이 생겨 지저분하다. 발밑 고리로 대신한다).</summary>
        public static bool RimLightOption = false;
        /// <summary>블랙홀처럼 림라이트가 꼭 필요한 맵에 들어갈 때 맵 쪽(SH)에서 켜고, 나올 때 끈다.</summary>
        public static bool RimLightRequiredByMap;
        public static bool RimLightOn => RimLightOption || RimLightRequiredByMap;
        /// <summary>TEMP: 실루엣 진하기 (기획에 값 없음).</summary>
        public static float SilhouetteAlpha = 0.75f;
        /// <summary>TEMP: 림라이트 색 (기획에는 "밝은 선"만 있다).</summary>
        public static Color RimColor = new Color(0.93f, 0.92f, 1f, 0.85f);

        /// <summary>발밑 고리를 켤지 정한다.</summary>
        public static bool FootRingEnabled = true;
        /// <summary>TEMP: 발밑 고리 진하기 (기획에 값 없음). 몸 알파(피격 점멸)를 곱한다.</summary>
        public static float FootRingAlpha = 0.85f;
        /// <summary>TEMP: 고리 가운데 줄을 부츠 맨 아랫줄보다 몇 px 위에 둘지 (기획에 값 없음).</summary>
        public static int FootRingRaisePx = 2;
        /// <summary>TEMP: 고리 안쪽 1px 테두리 색 (공용 팔레트 #151342, 밝은 바닥에서도 고리가 보이게).</summary>
        static readonly Color32 FootRingInnerColor = new Color32(0x15, 0x13, 0x42, 255);
        /// <summary>TEMP: 고리 바깥 1px 밝은 줄 색, 자리 P1~P4 (공용 팔레트에서 플레이어 색보다 한 단계 밝은 색, 기획에 값 없음).
        /// P1 은백은 이미 가장 밝은 색이라 더 밝은 줄이 구분되지 않아 넣지 않는다 (알파 0).</summary>
        static readonly Color32[] FootRingOuterColors =
        {
            new Color32(0, 0, 0, 0),            // P1 은백 → 바깥 줄 없음
            new Color32(0xF2, 0xD7, 0x68, 255), // P2 금 → #f2d768
            new Color32(0xCB, 0xCF, 0xE0, 255), // P3 연보라 → #cbcfe0
            new Color32(0xF6, 0xFD, 0xFD, 255), // P4 민트 → #f6fdfd
        };

        /// <summary>실루엣·쓰러짐 표시처럼 모든 그림 위에 보여야 하는 것의 정렬 값이다.</summary>
        public const int TopSortingOrder = 32767;

        const int OccludedBit = 128;
        const int PlayerBitsMask = 15;
        const string ShaderFolder = "PlayerVisibility/";

        static Material[] markMaterials;
        static Material[] silhouetteMaterials;
        static Material rimMaterial;
        static Material occluderMaterial;
        static Material footRingMaterial;
        static Sprite[][] footRingSprites; // [자리] → [앞 절반, 뒤 절반]

        // 고리 그림 크기 (px). 안쪽 타원 20x7(발을 감싸는 자리) + 바깥으로 자리 색 1px + 밝은 줄 1px = 24x11.
        const int RingW = 24, RingH = 11, RingPPU = 32;
        const int RingFrontRows = RingH / 2 + 1; // 가운데 줄까지(포함)는 앞 절반, 그 위는 뒤 절반

        SpriteRenderer main;
        PlayerNetwork net;
        SpriteRenderer mark, rim, silhouette, ringBack, ringFront;
        int appliedSlot = -1;

        /// <summary>이 플레이어의 몸 그림이다 (쓰러짐 표시가 머리 위치를 잴 때 쓴다).</summary>
        public SpriteRenderer Body => main;

        void Start()
        {
            net = GetComponent<PlayerNetwork>();
            main = FindBody();
            if (main == null || !EnsureMaterials()) return;

            mark = MakeLayer("_실루엣 표시 (스텐실)", markMaterials[0]);
            rim = MakeLayer("_림라이트", rimMaterial);
            silhouette = MakeLayer("_실루엣", silhouetteMaterials[0]);
            ringBack = MakeLayer("_발밑 고리 (뒤)", footRingMaterial);
            ringFront = MakeLayer("_발밑 고리 (앞)", footRingMaterial);

            if (GetComponent<DownedIndicator>() == null) gameObject.AddComponent<DownedIndicator>();
        }

        SpriteRenderer FindBody()
        {
            // 애니메이터·YSort·피격 점멸이 쓰는 것과 같은 렌더러 (자식 중 첫 SpriteRenderer)
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.sharedMaterial == null || sr.sharedMaterial.shader == null || !sr.sharedMaterial.shader.name.StartsWith("AstralKin/PlayerVisibility"))
                    return sr;
            return null;
        }

        SpriteRenderer MakeLayer(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(main.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = material;
            sr.enabled = false;
            return sr;
        }

        void LateUpdate()
        {
            if (main == null || mark == null) return;

            int slot = net != null ? net.Slot : 0;
            if (slot != appliedSlot)
            {
                appliedSlot = slot;
                mark.sharedMaterial = markMaterials[slot];
                silhouette.sharedMaterial = silhouetteMaterials[slot];
                var rs = FootRingSprites(slot);
                ringFront.sprite = rs[0];
                ringBack.sprite = rs[1];
            }

            bool visible = main.enabled && main.gameObject.activeInHierarchy && main.sprite != null;
            float bodyAlpha = main.color.a;

            Follow(mark, visible, main.sortingOrder);
            Follow(rim, visible && RimLightOn, main.sortingOrder + 1);
            Follow(silhouette, visible && SilhouetteEnabled, TopSortingOrder);

            var rc = RimColor;
            rc.a *= bodyAlpha;
            rim.color = rc;

            var sc = PlayerColors.Get(slot);
            sc.a = SilhouetteAlpha * Mathf.Max(0.4f, bodyAlpha); // 피격 점멸 중에는 같이 흐려진다
            silhouette.color = sc;

            UpdateFootRing(visible && FootRingEnabled && !(net != null && net.IsSpawned && net.IsDown), bodyAlpha);
        }

        // 고리를 발밑에 둔다. 몸 그림이 프레임마다 위아래로 움직여도(숨쉬기·공격) 고리는 바닥에 붙어 있게,
        // 그림 모양에서 부츠 맨 아랫줄을 찾아 그보다 FootRingRaisePx 위에 고리 가운데 줄을 맞춘다.
        void UpdateFootRing(bool on, float bodyAlpha)
        {
            if (ringFront.enabled != on) { ringFront.enabled = on; ringBack.enabled = on; }
            if (!on) return;
            float footY = FootY(main.sprite);
            var pos = new Vector3(0f, footY + (0.5f + FootRingRaisePx) / RingPPU, 0f);
            ringFront.transform.localPosition = pos;
            ringBack.transform.localPosition = pos;
            ringFront.sortingLayerID = main.sortingLayerID;
            ringBack.sortingLayerID = main.sortingLayerID;
            ringFront.sortingOrder = main.sortingOrder + 1;
            ringBack.sortingOrder = main.sortingOrder - 1;
            var c = new Color(1f, 1f, 1f, FootRingAlpha * bodyAlpha); // 색은 고리 그림에 들어 있다
            ringFront.color = c;
            ringBack.color = c;
        }

        /// <summary>그림에서 불투명 픽셀의 맨 아래(몸 기준 로컬 y)를 픽셀 격자에 맞춰 돌려준다.</summary>
        static float FootY(Sprite s)
        {
            var verts = s.vertices; // 빈 곳을 잘라 낸 그림 모양 (Tight 메시). 피벗 기준, 유닛 단위
            float min = float.MaxValue;
            for (int i = 0; i < verts.Length; i++) if (verts[i].y < min) min = verts[i].y;
            if (min == float.MaxValue) return 0f;
            float ppu = s.pixelsPerUnit;
            // 메시 꼭짓점은 픽셀 경계에서 조금 벗어날 수 있어 가까운 픽셀 경계로 맞추고,
            // Tight 메시는 불투명 픽셀보다 한 칸 바깥까지 감싸므로 한 칸 올린다 (SH 테스트 씬에서 맞춰 본 값)
            return Mathf.Round(min * ppu) / ppu + 1f / ppu;
        }

        void Follow(SpriteRenderer layer, bool on, int order)
        {
            if (layer.enabled != on) layer.enabled = on;
            if (!on) return;
            layer.sprite = main.sprite;
            layer.flipX = main.flipX;
            layer.flipY = main.flipY;
            layer.sortingLayerID = main.sortingLayerID;
            layer.sortingOrder = order;
        }

        // ---- 재질 (모든 플레이어가 같이 쓴다) ----

        /// <summary>가리는 물체(SilhouetteOccluder)가 쓰는 재질이다.</summary>
        public static Material OccluderMaterial => EnsureMaterials() ? occluderMaterial : null;

        static bool EnsureMaterials()
        {
            if (occluderMaterial != null) return true;
            var stencil = Resources.Load<Shader>(ShaderFolder + "PV_StencilOnly");
            var solid = Resources.Load<Shader>(ShaderFolder + "PV_Silhouette");
            var rimShader = Resources.Load<Shader>(ShaderFolder + "PV_RimLight");
            if (stencil == null || solid == null || rimShader == null)
            {
                Debug.LogWarning("[PlayerVisibility] 셰이더를 찾지 못했다 (Resources/PlayerVisibility).");
                return false;
            }

            markMaterials = new Material[PlayerColors.MaxPlayers];
            silhouetteMaterials = new Material[PlayerColors.MaxPlayers];
            for (int i = 0; i < PlayerColors.MaxPlayers; i++)
            {
                int bit = 1 << i;
                // 내 자리 비트를 켜고 가려짐 비트를 끈다 (나보다 뒤에 그려진 물체가 켠 가려짐은 내가 덮었으므로 지운다)
                markMaterials[i] = StencilMaterial(stencil, "PV_Mark_P" + (i + 1), bit, 255, bit | OccludedBit, CompareFunction.Always, StencilOp.Replace);
                // 내 자리 비트와 가려짐 비트가 둘 다 켜진 픽셀만 칠한다
                silhouetteMaterials[i] = StencilMaterial(solid, "PV_Silhouette_P" + (i + 1), bit | OccludedBit, bit | OccludedBit, 0, CompareFunction.Equal, StencilOp.Keep);
            }
            // 플레이어 비트가 하나라도 켜진 픽셀(0 < 값)에만 가려짐 비트를 켠다
            occluderMaterial = StencilMaterial(stencil, "PV_Occluder", OccludedBit, PlayerBitsMask, OccludedBit, CompareFunction.Less, StencilOp.Replace);
            rimMaterial = new Material(rimShader) { name = "PV_RimLight", hideFlags = HideFlags.DontSave };
            var ringShader = Resources.Load<Shader>(ShaderFolder + "PV_FootRing");
            footRingMaterial = new Material(ringShader != null ? ringShader : rimShader) { name = "PV_FootRing", hideFlags = HideFlags.DontSave };
            return true;
        }

        // 자리마다 고리 그림을 한 번 만들어 둔다. 앞 절반·뒤 절반 두 스프라이트의 기준점은 같은 곳(가운데 줄의 가운데)이다.
        static Sprite[] FootRingSprites(int slot)
        {
            slot = Mathf.Clamp(slot, 0, PlayerColors.MaxPlayers - 1);
            footRingSprites ??= new Sprite[PlayerColors.MaxPlayers][];
            var cached = footRingSprites[slot];
            if (cached != null && cached[0] != null && cached[1] != null) return cached;

            var tex = new Texture2D(RingW, RingH, TextureFormat.RGBA32, false)
            {
                name = "PV_FootRing_P" + (slot + 1), filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            float cx = (RingW - 1) * 0.5f, cy = (RingH - 1) * 0.5f;
            bool In(int x, int y, float ax, float ay)
            {
                if (x < 0 || y < 0 || x >= RingW || y >= RingH) return false;
                float dx = (x - cx) / ax, dy = (y - cy) / ay;
                return dx * dx + dy * dy <= 1f;
            }
            bool Inner(int x, int y) => In(x, y, 10f, 3.5f);  // 20x7
            bool Outer(int x, int y) => In(x, y, 11f, 4.5f);  // 22x9
            bool InnerEdge(int x, int y) => Inner(x, y) && (!Inner(x - 1, y) || !Inner(x + 1, y) || !Inner(x, y - 1) || !Inner(x, y + 1));
            bool NextTo(int x, int y, System.Func<int, int, bool> f) => f(x - 1, y) || f(x + 1, y) || f(x, y - 1) || f(x, y + 1);

            Color32 color = PlayerColors.Get(slot);
            Color32 outer = FootRingOuterColors[slot];
            var px = new Color32[RingW * RingH];
            for (int y = 0; y < RingH; y++)
                for (int x = 0; x < RingW; x++)
                {
                    bool hole = Inner(x, y) && !InnerEdge(x, y);
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (Outer(x, y) && !hole) c = color;                                // 플레이어 색 2px
                    else if (!Outer(x, y) && NextTo(x, y, Outer)) c = outer;            // 바깥 밝은 줄 1px
                    else if (hole && NextTo(x, y, InnerEdge)) c = FootRingInnerColor;    // 안쪽 남색 1px
                    px[y * RingW + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            float centerY = RingH * 0.5f;
            var front = Sprite.Create(tex, new Rect(0, 0, RingW, RingFrontRows), new Vector2(0.5f, centerY / RingFrontRows), RingPPU, 0, SpriteMeshType.FullRect);
            var back = Sprite.Create(tex, new Rect(0, RingFrontRows, RingW, RingH - RingFrontRows), new Vector2(0.5f, (centerY - RingFrontRows) / (RingH - RingFrontRows)), RingPPU, 0, SpriteMeshType.FullRect);
            front.name = "PV_FootRing_Front_P" + (slot + 1);
            back.name = "PV_FootRing_Back_P" + (slot + 1);
            front.hideFlags = HideFlags.DontSave;
            back.hideFlags = HideFlags.DontSave;
            return footRingSprites[slot] = new[] { front, back };
        }

        static Material StencilMaterial(Shader shader, string name, int reference, int readMask, int writeMask, CompareFunction comp, StencilOp pass)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            m.SetFloat("_StencilRef", reference);
            m.SetFloat("_StencilReadMask", readMask);
            if (m.HasProperty("_StencilWriteMask")) m.SetFloat("_StencilWriteMask", writeMask);
            m.SetFloat("_StencilComp", (float)comp);
            if (m.HasProperty("_StencilPass")) m.SetFloat("_StencilPass", (float)pass);
            return m;
        }
    }
}
