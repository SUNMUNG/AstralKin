using System;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도 인벤토리 방식 고르기 (12/9 NK: "이전 궤도 인벤토리와 지금 만드는 인벤토리를 골라 쓸 수 있는 디버그 모드").
    /// - Classic: 지금까지의 궤도 (입구 칸 규칙 포함, OrbitConfig.useEntryGate를 따른다).
    /// - Constellation: 별자리 잇기 시험 (입구 칸 없음, 아이템 화살표를 이어 선이 길수록 수치가 오른다).
    /// F1 치트 패널에서 바꾼다. 이 컴퓨터에만 기억한다 (PlayerPrefs). 본 게임 기본값은 Classic이다.
    /// TEMP: 별자리 잇기를 정식으로 쓸지는 NK가 시험 뒤에 정한다.
    /// </summary>
    public static class OrbitMode
    {
        public enum Kind
        {
            Classic = 0,
            Constellation = 1,
        }

        const string PrefKey = "AstralKin.OrbitMode";
        static bool loaded;
        static Kind current;

        /// <summary>방식이 바뀌었을 때.</summary>
        public static event Action Changed;

        public static Kind Current
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    current = (Kind)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 1);
                }
                return current;
            }
            set
            {
                if (Current == value) return;
                current = value;
                PlayerPrefs.SetInt(PrefKey, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>별자리 잇기 방식인지.</summary>
        public static bool IsConstellation => Current == Kind.Constellation;

        public static string Label(Kind kind) => kind == Kind.Constellation ? "별자리 잇기 (시험)" : "이전 궤도";
    }
}
