using System;
using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 히든 맵으로 가는 숨겨진 벽 (12/3 NK: 3·4맵에서 부술 수 있는 벽, 또는 특정 아이템을 가지고 벽에 상호작용하면 히든 맵으로 간다).
    /// 히든 맵으로 가는 문(RoomDoor, 태그 Room.HiddenTag)에 붙는다. 열리기 전에는 문이 벽처럼 길을 막는다.
    /// - 금 간 벽(Breakable): 플레이어 공격에 맞는다. 맞을 때마다 Damaged를 알린다 (몇 번에 부서지는지는 RunDirector가 센다).
    /// - 봉인된 벽(ItemSeal): 가까이에서 F를 누르면 Interacted를 알린다 (아이템이 있는지는 RunDirector가 본다).
    /// 벽이 열렸는지는 방장이 정해 모두에게 보낸다 (Room.HiddenWallOpen). 이 컴포넌트는 PC마다 따로 있고 네트워크 오브젝트가 아니다.
    /// 열리기 전에는 문 그림을 숨기고 그 자리를 벽으로 칠한다 (Room.InDoorGapPx). 벽 위에 금(금 간 벽)이나 금색 마름모(봉인된 벽) 표시만 보인다.
    /// TEMP: 표시 모양, 안내 글, 상호작용 거리는 기획서에 없어서 임시로 정했다. 최종 그림은 SH 담당.
    /// </summary>
    public class HiddenWall : MonoBehaviour, IDamageable
    {
        /// <summary>금 간 벽: 공격으로 부순다.</summary>
        public const int Breakable = 0;
        /// <summary>봉인된 벽: 특정 아이템을 가지고 F로 연다.</summary>
        public const int ItemSeal = 1;

        const float InteractRadius = 1.8f;
        static readonly Color CrackColor = new Color32(0xC0, 0xC1, 0xDB, 255);
        static readonly Color SealColor = new Color32(0xF0, 0xBE, 0x55, 255);

        /// <summary>이 PC의 플레이어 공격이 금 간 벽에 맞았을 때.</summary>
        public static event Action<HiddenWall> Damaged;
        /// <summary>이 PC의 플레이어가 봉인된 벽 앞에서 F를 눌렀을 때.</summary>
        public static event Action<HiddenWall> Interacted;

        static Sprite markSprite;

        SpriteRenderer body;
        SpriteRenderer mark;
        int kind;
        bool active;
        bool wasNear;
        float flashUntil;
        float openedAt = -100f;

        /// <summary>지금 숨겨진 벽으로 길을 막고 있는지 (열리면 false).</summary>
        public bool Active => active;
        public int Kind => kind;

        public Team Team => Team.Enemy;
        // 열린 직후에도 잠깐 참으로 둔다: 아이템 효과가 "맞힌 대상이 곧 맞을 수 없게 됨"을 처치로 세지 않게 한다 (열리면 충돌체가 꺼져서 더는 맞지 않는다)
        public bool CanBeHit => kind == Breakable && (active || Time.unscaledTime - openedAt < 3f);
        public Vector2 HitPoint => transform.position;

        public void TakeDamage(in DamageInfo info)
        {
            if (!active || kind != Breakable || info.SourceTeam != Team.Player) return;
            flashUntil = Time.unscaledTime + 0.12f;
            Damaged?.Invoke(this);
        }

        /// <summary>RoomDoor가 부른다: 숨겨진 벽으로 보일지(on), 어떤 벽인지(wallKind).</summary>
        public void Apply(SpriteRenderer renderer, bool on, int wallKind)
        {
            if (body == null) body = renderer;
            if (on == active && wallKind == kind) return;
            if (active && !on) openedAt = Time.unscaledTime;
            active = on;
            kind = wallKind;
            if (body != null) body.enabled = !on; // 열리기 전에는 문 그림을 숨긴다 (그 자리는 벽으로 칠해진다)
            if (on) EnsureMark();
            if (mark == null) return;
            mark.enabled = on;
            mark.color = kind == Breakable ? CrackColor : SealColor;
            // 금 간 벽: 비스듬한 가는 선. 봉인된 벽: 금색 마름모
            mark.transform.localScale = kind == Breakable ? new Vector3(0.1f, 0.9f, 1f) : new Vector3(0.45f, 0.45f, 1f);
            mark.transform.localRotation = Quaternion.Euler(0f, 0f, kind == Breakable ? 25f : 45f);
        }

        void EnsureMark()
        {
            if (mark != null) return;
            if (markSprite == null)
            {
                markSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
                markSprite.name = "HiddenWallMark_TEMP";
            }
            var go = new GameObject("HiddenWallMark_TEMP");
            go.transform.SetParent(transform, false);
            mark = go.AddComponent<SpriteRenderer>();
            mark.sprite = markSprite;
            if (body != null)
            {
                mark.sortingLayerID = body.sortingLayerID;
                mark.sortingOrder = body.sortingOrder + 1;
            }
        }

        void Update()
        {
            if (!active)
            {
                wasNear = false;
                return;
            }
            // 맞으면 표시가 잠깐 하얗게 번쩍인다
            if (mark != null) mark.color = Time.unscaledTime < flashUntil ? Color.white : kind == Breakable ? CrackColor : SealColor;
            if (kind != ItemSeal) return;
            var player = PlayerMotor.Local;
            bool near = player != null && !player.IsDowned && Vector2.Distance(player.transform.position, transform.position) <= InteractRadius;
            if (near && !wasNear) Notice.Show($"봉인된 벽이에요. {KeyBindings.Name(KeyBindings.GameAction.Interact)}를 눌러 보세요");
            wasNear = near;
            if (near && player.InputEnabled && KeyBindings.Pressed(KeyBindings.GameAction.Interact)) Interacted?.Invoke(this);
        }
    }
}
