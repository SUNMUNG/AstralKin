using UnityEngine;

namespace AstralKin.Player.StarChild
{
    /// <summary>
    /// 별의 아이 1단의 그림과 이펙트 시트를 모아 둔 에셋 (Assets/Art/Characters/StarChild/StarChild_Art.asset).
    /// 플레이어 프리팹의 StarChildKit이 이걸 들고, 별자리 검·스킬 이펙트·쓰러짐·구르기 이펙트 컴포넌트에 넘긴다.
    /// 2·3단은 아직 같은 몸 그림을 쓰고, 이펙트 색만 형태의 effectRamp로 바꾼다 (CharacterForm).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/StarChild Art", fileName = "StarChild_Art")]
    public class StarChildArt : ScriptableObject
    {
        [Tooltip("맨손 몸 그림 묶음 (대기, 달리기, 구르기, 공격 자리, Q, 피격). 형태의 animSet과 같은 것")]
        public CharacterAnimSet bodySet;

        [Header("기본 공격 1·2·3타와 강공격의 몸 그림 (별자리 검은 코드로 그린다)")]
        public CharacterAnimSet hit1;
        public CharacterAnimSet hit2;
        public CharacterAnimSet hit3;
        public CharacterAnimSet heavy;

        [Header("이펙트 시트 (이름으로 찾는다: fx_qwave_a0, fx_sl_se ...). Read/Write가 켜져 있어야 한다")]
        public Texture2D[] sheets = new Texture2D[0];

        [Header("구르기 이펙트의 무적 테두리 셰이더 (빌드에 들어가게 여기서 잡아 둔다)")]
        public Shader rollFillShader;

        [Header("HUD 스킬 칸 아이콘 (Q 초승달 검기, E 별빛 치유, R 별자리 검 강화)")]
        public Sprite iconQ;
        public Sprite iconE;
        public Sprite iconR;

        public Texture2D Sheet(string name)
        {
            if (sheets != null)
                foreach (var t in sheets)
                    if (t != null && t.name == name) return t;
            Debug.LogWarning("[StarChildArt] 이펙트 시트가 없다: " + name);
            return null;
        }
    }
}
