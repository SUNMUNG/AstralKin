using UnityEngine;

namespace AstralKin.Player.NebulaChild
{
    /// <summary>
    /// 성운의 아이 1단 그림 (12/10 SH 외형 확정, 앞·뒤·옆 디자인 시트).
    /// 아직 동작 그림과 스킬이 없어서 고를 수 있는 캐릭터는 아니다. 지금은 두 곳에서만 보인다:
    /// 캐릭터 선택 창의 두 번째 카드("준비 중"), F1 치트의 "외형 미리보기"(내 화면에서만 겉모습을 바꾼다).
    /// 그림 묶음은 Assets/Art/Characters/NebulaChild/Resources/NebulaChild_T1_AnimSet.asset (정지 그림 5칸만, 동작 없음).
    /// TEMP: 대각선(SE, NE) 칸은 그림이 아직 없어서 정면·뒷모습을 같이 쓴다. 5방향 그림은 애니메이션 작업 때 만든다.
    /// </summary>
    public static class NebulaChildArt
    {
        public const string DisplayName = "성운의 아이";
        /// <summary>싸움 방식 분류 (기획 초안: 보주를 띄워 지휘하는 마법형).</summary>
        public const string Kind = "마법";

        static CharacterAnimSet t1;

        /// <summary>1단 정지 그림 묶음. 없으면 null.</summary>
        public static CharacterAnimSet T1
        {
            get
            {
                if (t1 == null) t1 = Resources.Load<CharacterAnimSet>("NebulaChild_T1_AnimSet");
                return t1;
            }
        }

        /// <summary>정면 그림 (선택 카드용).</summary>
        public static Sprite Front => T1 != null ? T1.Rotation(Dir5.S) : null;
    }
}
