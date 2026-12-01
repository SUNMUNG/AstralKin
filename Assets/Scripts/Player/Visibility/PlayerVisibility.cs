using UnityEngine;
using UnityEngine.Rendering;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 캐릭터가 잘 보이게 하는 표시를 붙인다 (기획: 플레이어가 잘 보이게 하는 방법 5~7번).
    /// - 5번 가려질 때 실루엣: SilhouetteOccluder가 붙은 벽·큰 소품·보스 뒤에 들어가면, 가려진 부분만 플레이어 색 단색으로 보여 준다.
    /// - 6번 림라이트: 캐릭터 윗가장자리에 1px 밝은 선을 셰이더로 얹는다. 블랙홀 맵은 꼭 켜고(RimLightRequiredByMap), 다른 맵은 옵션(RimLightOption)이다.
    /// - 7번 쓰러진 동료 표시: DownedIndicator가 맡는다. 여기서 같이 붙인다.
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
        /// <summary>림라이트 옵션이다. TEMP: 옵션 기본값이 아직 정해지지 않아 켜 두었다.</summary>
        public static bool RimLightOption = true;
        /// <summary>블랙홀처럼 림라이트가 꼭 필요한 맵에 들어갈 때 맵 쪽(SH)에서 켜고, 나올 때 끈다.</summary>
        public static bool RimLightRequiredByMap;
        public static bool RimLightOn => RimLightOption || RimLightRequiredByMap;
        /// <summary>TEMP: 실루엣 진하기 (기획에 값 없음).</summary>
        public static float SilhouetteAlpha = 0.75f;
        /// <summary>TEMP: 림라이트 색 (기획에는 "밝은 선"만 있다).</summary>
        public static Color RimColor = new Color(0.93f, 0.92f, 1f, 0.85f);

        /// <summary>실루엣·쓰러짐 표시처럼 모든 그림 위에 보여야 하는 것의 정렬 값이다.</summary>
        public const int TopSortingOrder = 32767;

        const int OccludedBit = 128;
        const int PlayerBitsMask = 15;
        const string ShaderFolder = "PlayerVisibility/";

        static Material[] markMaterials;
        static Material[] silhouetteMaterials;
        static Material rimMaterial;
        static Material occluderMaterial;

        SpriteRenderer main;
        PlayerNetwork net;
        SpriteRenderer mark, rim, silhouette;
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
            return true;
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
