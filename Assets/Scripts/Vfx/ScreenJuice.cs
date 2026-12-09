using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 화면 생동감 1~4번 (SH 12/9, 시험 페이지 https://claude.ai/artifact/BnuuWHP7mmD7H2bkBXGGAE 에서 '1~4번 먼저'로 고름).
    /// 1) 하얀 피격 번쩍: 맞은 적이 반투명 깜빡임 대신 흰 실루엣으로 번쩍 (HitFlash.WhiteOnHit, 적만. 플레이어는 무적 깜빡임 그대로).
    /// 2) 발광 부분만 블룸: 블룸 기준을 밝기 1 위로 올리고, 맵의 발광 픽셀(MoodLit)과 이펙트의 밝은 심(FxGlow)만 1보다 밝게 낸다.
    ///    흰 머리·분홍 몹처럼 원래 밝은 그림은 더 이상 번지지 않는다 (PostFx).
    /// 3) 타격 빛: 적이 맞은 자리에 0.2초짜리 빛 하나 (MoodLighting.Flash). 바닥·소품만 밝아지고 캐릭터·적은 원래 밝기.
    /// 4) 픽셀 입자: 타격 불꽃, 달릴 때 발먼지 (PixelParticles). 1픽셀, 그림 픽셀 단위로 맞춘 자리, 회전 없음.
    /// 모두 각자 화면에서만 그린다 (네트워크로 보내지 않는다). Enabled = false면 이 PR 전 화면으로 돌아간다 (실제 흐름 시험에서 L 키).
    /// 수치는 모두 TEMP.
    /// </summary>
    public static class ScreenJuice
    {
        /// <summary>1~4번 전체 켜기/끄기. 끄면 예전 블룸(밝기 0.65 기준)과 반투명 깜빡임으로 돌아간다.</summary>
        public static bool Enabled = true;

        /// <summary>
        /// 옵션 '접근성 > 번쩍임 줄이기' (12/9). 켜면 하얀 피격 번쩍 대신 예전 반투명 깜빡임, 타격 빛 없음, 블룸 절반.
        /// 각자 화면에서만 적용된다. GameSettings가 넣는다 (저장값이 static에 남도록 여기서는 초기화하지 않는다).
        /// </summary>
        public static bool ReduceFlashing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Enabled = true;
    }

    /// <summary>
    /// 이펙트 스프라이트에 입히는 공용 발광 재질 (AstralKin/Vfx/FxGlow). 밝은 픽셀만 HDR로 내서 블룸이 이펙트에만 걸린다.
    /// 셰이더를 못 찾으면(빌드에서 빠짐 등) 아무것도 바꾸지 않는다 (기본 스프라이트 재질 그대로).
    /// </summary>
    public static class FxGlow
    {
        static Material material;
        static Material flashMaterial;
        static bool missing, flashMissing; // 셰이더를 못 찾았으면 다시 찾지 않는다

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            material = null; flashMaterial = null;
            missing = false; flashMissing = false;
        }

        /// <summary>공용 발광 재질. 없으면 null.</summary>
        public static Material Material
        {
            get
            {
                if (material == null && !missing)
                {
                    var sh = Resources.Load<Shader>("FxGlow/FxGlow");
                    if (sh != null) material = new Material(sh) { name = "FxGlow (runtime)" };
                    else { missing = true; Debug.LogWarning("[FxGlow] FxGlow 셰이더를 못 찾았다. 이펙트는 기본 재질로 그린다."); }
                }
                return material;
            }
        }

        /// <summary>하얀 피격 번쩍용 재질 (AstralKin/Vfx/FlashFill). 없으면 null.</summary>
        public static Material FlashMaterial
        {
            get
            {
                if (flashMaterial == null && !flashMissing)
                {
                    var sh = Resources.Load<Shader>("FxGlow/FlashFill");
                    if (sh != null) flashMaterial = new Material(sh) { name = "FlashFill (runtime)" };
                    else flashMissing = true;
                }
                return flashMaterial;
            }
        }

        /// <summary>이 이펙트 렌더러에 발광 재질을 입힌다.</summary>
        public static SpriteRenderer Apply(SpriteRenderer sr)
        {
            if (sr == null) return sr;
            var m = Material;
            if (m != null) sr.sharedMaterial = m;
            return sr;
        }
    }
}
