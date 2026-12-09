using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.GameUI;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Meta;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.Sound
{
    /// <summary>
    /// 게임에서 일어나는 일을 듣고 효과음을 튼다 (소리 파일과 크기는 Sfx). 게임이 켜지면 저절로 하나 생겨서 씬이 바뀌어도 남는다.
    /// 다른 코드를 되도록 건드리지 않으려고, 이벤트가 있는 것은 이벤트로 듣고 없는 것은 매 프레임 상태가 바뀌는 순간을 본다.
    /// - 전투: 공격·강공격(모으기 시작·가득)·Q·E·R·대시·피격·쓰러짐·일어남·별가루 부족, 적 피격·처치, 보스 등장·처치
    /// - 판 흐름: 싸움 시작, 방 클리어, 맵 클리어, 판 클리어, 전멸, 결과, 포털 열림, 맵 이동, 문 지나가기
    /// - 상호작용: 상자, 카드 고르기, 숨겨진 벽, 마을 시설(F), 줍기, 소모품
    /// - 상점·인벤토리: 사기, 궤도에 넣기·빼기·돌리기·줄기 잠금·시너지 켜짐, 별빛 나무 구매
    /// - 화면: 버튼 위에 올리기·누르기, 창 열기·닫기
    /// 이벤트도 상태도 밖에서 볼 수 없는 몇 가지(슬롯머신, 상점 경고, 카드 고르기, 핑)는 그 코드에서 Sfx.Play를 직접 부른다.
    /// 이 PC의 플레이어 소리만 낸다 (동료의 공격·대시 소리는 아직 없다).
    /// TEMP (12/9 NK): 어느 때 어느 소리를 낼지는 기획서에 없어서 임시로 정했다.
    /// </summary>
    public class SfxHooks : MonoBehaviour
    {
        static SfxHooks instance;

        PlayerMotor hookedMotor;
        PlayerHealth hookedHealth;
        PlayerInventory hookedInventory;
        PlayerForm hookedForm;
        PlayerCombat hookedCombat;
        Room hookedRoom;

        int lastCurrency, lastStarlight;
        bool wasCharging, wasChargeFull, wasUltReady, wasPortal, wasChoice;
        int lastFloor = -1;
        bool lastRest;
        int lastWindows;
        ShopView shopView;
        float nextShopFind;

        // 상자: 이미 소리를 낸 상자 (열림 표시가 나중에 켜져도 다시 내지 않는다)
        readonly HashSet<RewardChest> chestsSounded = new HashSet<RewardChest>();
        // 숨겨진 벽: 때리거나 F를 누른 벽이 곧 열리는지 지켜본다
        readonly List<HiddenWall> wallsWatched = new List<HiddenWall>();
        readonly List<float> wallsWatchedUntil = new List<float>();

        // 궤도: 바뀌기 전 모습 (넣기·빼기·돌리기를 가려낸다)
        readonly List<ItemData> orbitBefore = new List<ItemData>();
        readonly List<ItemData> orbitNow = new List<ItemData>();
        int synergyBefore;

        // 화면: 마우스 아래 누를 수 있는 것
        readonly List<RaycastResult> rayResults = new List<RaycastResult>();
        PointerEventData pointerData;
        EventSystem pointerSystem;
        GameObject hovered;
        Vector2 lastMouse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("SfxHooks");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SfxHooks>();
        }

        void OnEnable()
        {
            Enemy.AnyDamaged += OnEnemyDamaged;
            Enemy.AnyDeathShown += OnEnemyDeathShown;
            RunDirector.RunStarted += OnRunStarted;
            RunDirector.FloorCleared += OnFloorCleared;
            RunDirector.RunCleared += OnRunCleared;
            RunSummary.Settled += OnSettled;
            RunCurrency.Changed += OnCurrencyChanged;
            MetaSave.Changed += OnMetaChanged;
            HiddenWall.Damaged += OnWallDamaged;
            HiddenWall.Interacted += OnWallInteracted;
            HubSpot.Used += OnHubSpotUsed;
            PlayerNetwork.AllPlayersDown += OnAllPlayersDown;
            lastCurrency = RunCurrency.Amount;
            lastStarlight = MetaSave.Starlight;
        }

        void OnDisable()
        {
            Enemy.AnyDamaged -= OnEnemyDamaged;
            Enemy.AnyDeathShown -= OnEnemyDeathShown;
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.FloorCleared -= OnFloorCleared;
            RunDirector.RunCleared -= OnRunCleared;
            RunSummary.Settled -= OnSettled;
            RunCurrency.Changed -= OnCurrencyChanged;
            MetaSave.Changed -= OnMetaChanged;
            HiddenWall.Damaged -= OnWallDamaged;
            HiddenWall.Interacted -= OnWallInteracted;
            HubSpot.Used -= OnHubSpotUsed;
            PlayerNetwork.AllPlayersDown -= OnAllPlayersDown;
            HookPlayer(null);
            HookRoom(null);
        }

        void Update()
        {
            HookPlayer(PlayerMotor.Local);
            HookRoom(Room.Current);
            WatchCombat();
            WatchRun();
            WatchChests();
            WatchWalls();
            WatchWindows();
            WatchPointer();
        }

        // ---- 이 PC의 플레이어 ----

        void HookPlayer(PlayerMotor motor)
        {
            if (motor == hookedMotor) return;
            if (hookedMotor != null)
            {
                hookedMotor.ActionPlayed -= OnAction;
                hookedMotor.Dashed -= OnDashed;
            }
            if (hookedHealth != null)
            {
                hookedHealth.Hurt -= OnHurt;
                hookedHealth.Downed -= OnDowned;
                hookedHealth.Revived -= OnRevived;
            }
            if (hookedInventory != null)
            {
                hookedInventory.Acquired -= OnAcquired;
                hookedInventory.ConsumableUsed -= OnConsumableUsed;
                hookedInventory.ConsumableRefused -= OnConsumableRefused;
                hookedInventory.Orbit.Changed -= OnOrbitChanged;
                hookedInventory.Orbit.SpokeLocked -= OnSpokeLocked;
            }
            if (hookedForm != null) hookedForm.FormChanged -= OnFormChanged;
            if (hookedCombat != null) hookedCombat.StardustShort -= OnStardustShort;

            hookedMotor = motor;
            hookedHealth = motor != null ? motor.GetComponent<PlayerHealth>() : null;
            hookedInventory = motor != null ? motor.GetComponent<PlayerInventory>() : null;
            hookedForm = motor != null ? motor.GetComponent<PlayerForm>() : null;
            hookedCombat = motor != null ? motor.GetComponent<PlayerCombat>() : null;
            wasCharging = wasChargeFull = false;
            wasUltReady = hookedCombat != null && hookedCombat.UltReady;

            if (hookedMotor != null)
            {
                hookedMotor.ActionPlayed += OnAction;
                hookedMotor.Dashed += OnDashed;
            }
            if (hookedHealth != null)
            {
                hookedHealth.Hurt += OnHurt;
                hookedHealth.Downed += OnDowned;
                hookedHealth.Revived += OnRevived;
            }
            if (hookedInventory != null)
            {
                hookedInventory.Acquired += OnAcquired;
                hookedInventory.ConsumableUsed += OnConsumableUsed;
                hookedInventory.ConsumableRefused += OnConsumableRefused;
                hookedInventory.Orbit.Changed += OnOrbitChanged;
                hookedInventory.Orbit.SpokeLocked += OnSpokeLocked;
                SnapshotOrbit(orbitBefore);
                synergyBefore = SynergySum();
            }
            if (hookedForm != null) hookedForm.FormChanged += OnFormChanged;
            if (hookedCombat != null) hookedCombat.StardustShort += OnStardustShort;
        }

        void OnAction(PlayerAction action, Vector2 dir, float duration)
        {
            switch (action)
            {
                case PlayerAction.Attack: Sfx.Play("attack"); break;
                case PlayerAction.Heavy: Sfx.Play("heavy"); break;
                case PlayerAction.SkillQ: Sfx.Play("skill_q"); break;
                case PlayerAction.SkillE:
                    bool heal = hookedMotor == null || hookedMotor.Config == null || hookedMotor.Config.eKind == SkillEKind.Heal;
                    Sfx.Play(heal ? "skill_heal" : "skill_dash");
                    break;
                case PlayerAction.Ult: Sfx.Play("ult"); break;
            }
        }

        void OnDashed(Vector2 dir) => Sfx.Play("dash");
        void OnHurt(float amount) => Sfx.Play("hurt");
        void OnDowned() => Sfx.Play("down");
        void OnRevived() => Sfx.Play("revive");
        void OnStardustShort(PlayerCombat.SkillSlot slot) => Sfx.Play("stardust_short");
        void OnConsumableUsed(ItemData item, int slot) => Sfx.Play("consumable_use");
        void OnConsumableRefused(ItemData item, string reason) => Sfx.Play("deny");

        void OnAcquired(ItemData item)
        {
            bool high = item != null && (item.grade >= ItemGrade.Legendary || item.kind == ItemKind.EvolutionStone);
            Sfx.Play(high ? "item_get_high" : "item_get");
        }

        void OnFormChanged(CharacterForm previous, CharacterForm current)
        {
            if (previous != null && current != null && current.tier > previous.tier) Sfx.Play("evolve");
        }

        /// <summary>강공격 모으기(시작·가득)와 R 게이지가 가득 찬 순간.</summary>
        void WatchCombat()
        {
            if (hookedCombat == null) return;
            // 짧게 눌렀다 떼는 강공격에는 모으는 소리를 내지 않는다 (조금 모였을 때부터)
            bool charging = hookedCombat.IsCharging && hookedCombat.Charge01 >= 0.2f;
            bool full = hookedCombat.IsCharging && hookedCombat.Charge01 >= 0.999f;
            if (charging && !wasCharging && !full) Sfx.Play("charge_start");
            if (full && !wasChargeFull) Sfx.Play("charge_full");
            wasCharging = charging;
            wasChargeFull = full;

            bool ready = hookedCombat.UltReady;
            if (ready && !wasUltReady) Sfx.Play("ult_ready");
            wasUltReady = ready;
        }

        // ---- 적 ----

        void OnEnemyDamaged(Enemy enemy) => Sfx.Play("enemy_hit");
        void OnEnemyDeathShown(Enemy enemy) => Sfx.Play(enemy != null && enemy.IsBoss ? "boss_die" : "enemy_die");

        // ---- 방·판 ----

        void HookRoom(Room room)
        {
            if (room == hookedRoom) return;
            bool moved = hookedRoom != null && room != null;
            if (hookedRoom != null)
            {
                hookedRoom.Cleared -= OnRoomCleared;
                hookedRoom.FightStarted -= OnFightStarted;
            }
            hookedRoom = room;
            if (hookedRoom != null)
            {
                hookedRoom.Cleared += OnRoomCleared;
                hookedRoom.FightStarted += OnFightStarted;
            }
            if (moved && RunActive) Sfx.Play("door_pass");
        }

        static bool RunActive
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            }
        }

        static bool InBossRoom
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && run.CurrentNode == NodeType.Boss;
            }
        }

        void OnFightStarted(Room room) => Sfx.Play(InBossRoom ? "boss_appear" : "fight_start");

        void OnRoomCleared(Room room)
        {
            // 보스 방은 맵 클리어 소리가 따로 난다
            if (room != null && room.WaveCount > 0 && !InBossRoom) Sfx.Play("room_clear");
        }

        void OnRunStarted(RunDirector run) => Sfx.Play("warp");
        void OnFloorCleared(RunDirector run) => Sfx.Play("map_clear");
        void OnRunCleared(RunDirector run) => Sfx.Play("run_clear");
        void OnSettled(RunResult result) => Sfx.Play("result");
        void OnAllPlayersDown() => Sfx.Play("game_over");

        /// <summary>다음 맵으로 가는 포털이 열린 순간과, 포털을 타고 맵(또는 대기방)이 바뀐 순간.</summary>
        void WatchRun()
        {
            var run = RunDirector.Instance;
            if (run == null || !run.IsSpawned || run.CurrentPhase == RunDirector.Phase.Idle)
            {
                wasPortal = false;
                lastFloor = -1;
                return;
            }
            bool portal = run.PortalOpen && run.CurrentPhase == RunDirector.Phase.FloorCleared;
            if (portal && !wasPortal) Sfx.Play("portal_open");
            wasPortal = portal;

            int floor = run.Floor;
            bool rest = run.InRestStop;
            if (lastFloor >= 0 && (floor != lastFloor || rest != lastRest)) Sfx.Play("warp");
            lastFloor = floor;
            lastRest = rest;
        }

        // ---- 상자·카드 ----

        void WatchChests()
        {
            var choice = ChoiceView.Instance;
            bool choiceOpen = choice != null && choice.IsOpen;
            if (choiceOpen && !wasChoice)
            {
                Sfx.Play("cards_show");
                // 고르기 상자(엘리트·보스)는 카드가 뜨는 순간이 상자를 여는 순간이다
                var near = NearestClosedChest(1.5f);
                if (near != null && chestsSounded.Add(near)) Sfx.Play("chest_open");
            }
            wasChoice = choiceOpen;

            if (RewardChest.All.Count == 0)
            {
                if (chestsSounded.Count > 0) chestsSounded.Clear();
                return;
            }
            // 판이 끝나 치워지는 상자는 소리를 내지 않는다
            var run = RunDirector.Instance;
            bool runOver = run != null && run.CurrentPhase == RunDirector.Phase.RunCleared;
            foreach (var chest in RewardChest.All)
            {
                if (chest == null || !chest.Opened || !chestsSounded.Add(chest)) continue;
                if (!runOver) Sfx.Play("chest_open");
            }
        }

        static RewardChest NearestClosedChest(float within)
        {
            var motor = PlayerMotor.Local;
            if (motor == null) return null;
            RewardChest best = null;
            float bestDist = within;
            foreach (var chest in RewardChest.All)
            {
                if (chest == null || chest.Opened) continue;
                float d = Vector2.Distance(chest.transform.position, motor.transform.position);
                if (d <= bestDist) { best = chest; bestDist = d; }
            }
            return best;
        }

        // ---- 숨겨진 벽·마을 시설 ----

        void OnWallDamaged(HiddenWall wall)
        {
            Sfx.Play("wall_hit");
            WatchWall(wall);
        }

        void OnWallInteracted(HiddenWall wall)
        {
            Sfx.Play("interact");
            WatchWall(wall);
        }

        void WatchWall(HiddenWall wall)
        {
            if (wall == null) return;
            int i = wallsWatched.IndexOf(wall);
            if (i >= 0) { wallsWatchedUntil[i] = Time.unscaledTime + 2f; return; }
            wallsWatched.Add(wall);
            wallsWatchedUntil.Add(Time.unscaledTime + 2f);
        }

        void WatchWalls()
        {
            for (int i = wallsWatched.Count - 1; i >= 0; i--)
            {
                var wall = wallsWatched[i];
                bool gone = wall == null;
                if (!gone && !wall.Active)
                {
                    Sfx.Play(wall.Kind == HiddenWall.Breakable ? "wall_break" : "seal_open");
                    gone = true;
                }
                if (gone || Time.unscaledTime > wallsWatchedUntil[i])
                {
                    wallsWatched.RemoveAt(i);
                    wallsWatchedUntil.RemoveAt(i);
                }
            }
        }

        void OnHubSpotUsed(HubSpot spot) => Sfx.Play("interact");

        // ---- 재화·별빛 ----

        void OnCurrencyChanged()
        {
            int now = RunCurrency.Amount;
            if (now > lastCurrency) Sfx.Play("coin");
            // 판이 끝나 재화가 비워질 때는 소리를 내지 않는다: 상점이나 인벤토리(빼기)가 열려 있을 때 줄어든 것만 "샀다"로 본다
            else if (now < lastCurrency && (ShopOpen || InventoryOpen)) Sfx.Play("buy");
            lastCurrency = now;
        }

        void OnMetaChanged()
        {
            int now = MetaSave.Starlight;
            if (now < lastStarlight && (MetaTreeView.IsOpen || MetaAltarView.IsOpen)) Sfx.Play("meta_buy");
            lastStarlight = now;
        }

        // ---- 궤도 인벤토리 ----

        void SnapshotOrbit(List<ItemData> into)
        {
            into.Clear();
            if (hookedInventory == null) return;
            var orbit = hookedInventory.Orbit;
            for (int r = 0; r <= (int)OrbitRing.Core; r++)
            {
                var ring = (OrbitRing)r;
                for (int s = 0; s < OrbitInventory.SlotCount(ring); s++)
                    into.Add(orbit.Get(ring, s));
            }
        }

        int SynergySum()
        {
            if (hookedInventory == null) return 0;
            var orbit = hookedInventory.Orbit;
            int sum = 0;
            for (int i = 0; i < 6; i++) sum += orbit.SynergyTier(i);
            for (int s = 0; s < OrbitInventory.Spokes; s++) sum += orbit.SpokeSynergyTier(s);
            return sum;
        }

        void OnOrbitChanged()
        {
            SnapshotOrbit(orbitNow);
            int synergyNow = SynergySum();
            // 화면을 열고 손으로 바꾼 것만 소리를 낸다 (판이 끝나 비워질 때 등은 조용히)
            if (InventoryOpen || ShopOpen)
            {
                int before = Count(orbitBefore), now = Count(orbitNow);
                if (now > before) Sfx.Play("inv_place");
                else if (now < before) Sfx.Play("inv_remove");
                else if (!Same(orbitBefore, orbitNow)) Sfx.Play("inv_rotate");
                if (synergyNow > synergyBefore) Sfx.Play("synergy_on");
            }
            orbitBefore.Clear();
            orbitBefore.AddRange(orbitNow);
            synergyBefore = synergyNow;
        }

        void OnSpokeLocked(int spoke)
        {
            if (InventoryOpen || ShopOpen) Sfx.Play("spoke_lock");
        }

        static int Count(List<ItemData> cells)
        {
            int n = 0;
            foreach (var c in cells) if (c != null) n++;
            return n;
        }

        static bool Same(List<ItemData> a, List<ItemData> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ---- 창 ----

        static bool InventoryOpen
        {
            get
            {
                var view = OrbitInventoryView.Instance;
                return view != null && view.IsOpen;
            }
        }

        bool ShopOpen => shopView != null && shopView.IsOpen;

        /// <summary>창이 열리고 닫히는 순간 (인벤토리, 상점, 일시정지, 캐릭터 정보, 별빛 나무, 제단).</summary>
        void WatchWindows()
        {
            if (shopView == null && Time.unscaledTime >= nextShopFind)
            {
                nextShopFind = Time.unscaledTime + 1f;
                shopView = FindAnyObjectByType<ShopView>(FindObjectsInactive.Include);
            }
            bool shop = ShopOpen;
            int windows = (InventoryOpen ? 1 : 0) + (shop ? 1 : 0) + (PauseMenu.IsOpen ? 1 : 0)
                          + (CharacterInfoView.IsOpen ? 1 : 0) + (MetaTreeView.IsOpen ? 1 : 0) + (MetaAltarView.IsOpen ? 1 : 0);
            if (windows > lastWindows) Sfx.Play(shop && lastWindows == 0 ? "shop_open" : "ui_open");
            else if (windows < lastWindows) Sfx.Play("ui_close");
            lastWindows = windows;
        }

        // ---- 버튼 위에 올리기·누르기 ----

        /// <summary>
        /// 마우스 아래에 누를 수 있는 UI(버튼, 칸, 카드)가 있으면 올린 순간과 누른 순간에 소리를 낸다.
        /// 화면마다 버튼을 만드는 코드가 달라서, 버튼 코드에 넣는 대신 여기서 한꺼번에 본다.
        /// </summary>
        void WatchPointer()
        {
            var mouse = Mouse.current;
            var system = EventSystem.current;
            if (mouse == null || system == null) { hovered = null; return; }
            Vector2 pos = mouse.position.ReadValue();
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            // 마우스가 가만히 있고 누르지도 않았으면 다시 찾지 않는다 (가만히 있는 동안 창이 바뀐 것은 다음에 움직일 때 본다)
            if (!pressed && pos == lastMouse) return;
            lastMouse = pos;

            if (pointerData == null || pointerSystem != system)
            {
                pointerData = new PointerEventData(system);
                pointerSystem = system;
            }
            pointerData.position = pos;
            rayResults.Clear();
            system.RaycastAll(pointerData, rayResults);
            var target = rayResults.Count > 0 ? ClickTarget(rayResults[0].gameObject) : null;

            if (target != hovered)
            {
                hovered = target;
                if (target != null && !pressed) Sfx.Play("ui_hover");
            }
            if (pressed && target != null) Sfx.Play("ui_click");
        }

        /// <summary>그 UI 조각을 눌렀을 때 누르기를 받는 오브젝트 (없거나 꺼진 버튼이면 null).</summary>
        static GameObject ClickTarget(GameObject go)
        {
            if (go == null) return null;
            var selectable = go.GetComponentInParent<Selectable>();
            if (selectable != null) return selectable.IsInteractable() ? selectable.gameObject : null;
            return ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);
        }
    }
}
