using System.Reflection;
using UnityEngine;

namespace Campus.EditorTools.SpeedrunBot
{
    /// <summary>
    /// 集中缓存反射句柄：仅用于读取画面上可见的游戏状态与合法 UI/摇杆输入口，
    /// 避免在 Assets/Scripts 正式代码中留下任何测试/Bot 侵入接口。
    /// </summary>
    internal static class BotReflect
    {
        private const BindingFlags NonPubInst = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags NonPubStat = BindingFlags.Static | BindingFlags.NonPublic;

        public static readonly MethodInfo SetJoyMove =
            typeof(VirtualJoystick).GetProperty("MoveVector", BindingFlags.Static | BindingFlags.Public)?.GetSetMethod(true);

        public static readonly MethodInfo MenuStartGame = typeof(GameMenu).GetMethod("StartGameFromMenu", NonPubInst);
        public static readonly FieldInfo MenuStarting = typeof(GameMenu).GetField("startingGame", NonPubInst);
        public static readonly MethodInfo MenuCycleVfx = typeof(GameMenu).GetMethod("CycleVfxQuality", NonPubInst);

        public static readonly FieldInfo TalentCurrentInst = typeof(TalentPanel).GetField("Current", NonPubStat);
        public static readonly FieldInfo TalentOptions = typeof(TalentPanel).GetField("current", NonPubInst);
        public static readonly FieldInfo TalentGuard = typeof(TalentPanel).GetField("inputGuard", NonPubInst);
        public static readonly MethodInfo TalentCardClick = typeof(TalentPanel).GetMethod("OnCardClicked", NonPubInst);
        public static readonly MethodInfo TalentSkipClick = typeof(TalentPanel).GetMethod("OnSkipClicked", NonPubInst);

        public static readonly FieldInfo RelicPicks = typeof(RelicPanel).GetField("picks", NonPubInst);
        public static readonly FieldInfo RelicGuard = typeof(RelicPanel).GetField("inputGuard", NonPubInst);
        public static readonly MethodInfo RelicCardClick = typeof(RelicPanel).GetMethod("OnCardClicked", NonPubInst);

        public static readonly FieldInfo PartMode = typeof(PartAssignPanel).GetField("mode", NonPubInst);
        public static readonly FieldInfo PartCandidates = typeof(PartAssignPanel).GetField("candidates", NonPubInst);
        public static readonly FieldInfo PartSlotToCand = typeof(PartAssignPanel).GetField("slotToCandidate", NonPubInst);
        public static readonly FieldInfo PartCurrent = typeof(PartAssignPanel).GetField("currentPart", NonPubInst);
        public static readonly FieldInfo PartTargetWeapon = typeof(PartAssignPanel).GetField("targetWeapon", NonPubInst);
        public static readonly FieldInfo PartGuard = typeof(PartAssignPanel).GetField("inputGuard", NonPubInst);
        public static readonly MethodInfo PartCardClick = typeof(PartAssignPanel).GetMethod("OnCardClicked", NonPubInst);
        public static readonly MethodInfo PartReplaceClick = typeof(PartAssignPanel).GetMethod("OnReplaceSlotClicked", NonPubInst);
        public static readonly MethodInfo PartCancelClick = typeof(PartAssignPanel).GetMethod("OnCancelButtonClicked", NonPubInst);

        public static readonly FieldInfo SwapPending = typeof(WeaponSwapPanel).GetField("pending", NonPubInst);
        public static readonly FieldInfo SwapGuard = typeof(WeaponSwapPanel).GetField("inputGuard", NonPubInst);
        public static readonly MethodInfo SwapChoose = typeof(WeaponSwapPanel).GetMethod("Choose", NonPubInst);
        public static readonly MethodInfo SwapCancel = typeof(WeaponSwapPanel).GetMethod("Cancel", NonPubInst);

        public static readonly FieldInfo VisitZonesList = typeof(VisitZonesMechanic).GetField("zones", NonPubStat);
        public static readonly FieldInfo VisitVisitedList = typeof(VisitZonesMechanic).GetField("visited", NonPubStat);

        public static readonly FieldInfo StatueInst = typeof(StatueMechanic).GetField("instance", NonPubStat);
        public static readonly FieldInfo StatueData = typeof(StatueMechanic).GetField("statue", NonPubStat);
        public static readonly FieldInfo StatueCooldownUntil = typeof(StatueMechanic).GetField("cooldownUntil", NonPubInst);
        public static readonly FieldInfo StatueBossTiles = typeof(StatueBoss).GetField("tiles", NonPubInst);

        public static readonly FieldInfo KtxMechInst = typeof(KtxLabMechanic).GetField("instance", NonPubStat);
        public static readonly FieldInfo KtxMechStations = typeof(KtxLabMechanic).GetField("stations", NonPubInst);
        public static readonly FieldInfo KtxMechCablePhase = typeof(KtxLabMechanic).GetField("cablePhase", NonPubInst);

        public static readonly FieldInfo KtxBossStage = typeof(KtxBoss).GetField("stage", NonPubInst);
        public static readonly FieldInfo KtxBossTransitioning = typeof(KtxBoss).GetField("transitioning", NonPubInst);
        public static readonly FieldInfo KtxBossBeams = typeof(KtxBoss).GetField("beamBars", NonPubInst);

        public static readonly FieldInfo ProjVel = typeof(EnemyProjectile).GetField("velocity", NonPubInst);
        public static readonly FieldInfo ProjRad = typeof(EnemyProjectile).GetField("radius", NonPubInst);

        public static readonly FieldInfo GzActive = typeof(GroundZone).GetField("Active", NonPubStat);
        public static readonly FieldInfo GzDamagesPlayer = typeof(GroundZone).GetField("damagesPlayer", NonPubInst);
        public static readonly FieldInfo GzRadius = typeof(GroundZone).GetField("radius", NonPubInst);

        public static readonly FieldInfo GsActive = typeof(GroundSpike).GetField("Active", NonPubStat);
        public static readonly FieldInfo GsRadius = typeof(GroundSpike).GetField("radius", NonPubInst);

        public static readonly FieldInfo MechCarts = typeof(MapMechanics).GetField("carts", NonPubInst);
        public static readonly FieldInfo MechPetals = typeof(MapMechanics).GetField("petals", NonPubInst);

        public static readonly FieldInfo MapPortalsField = typeof(MapManager).GetField("portals", NonPubInst);
        public static readonly FieldInfo MapIgnorePortal = typeof(MapManager).GetField("ignorePortalUntilExit", NonPubInst);

        public static readonly FieldInfo EndIsClear = typeof(EndOverlay).GetField("isClear", NonPubInst);
        public static readonly FieldInfo EndLine2 = typeof(EndOverlay).GetField("line2", NonPubInst);
        public static readonly FieldInfo EndInstance = typeof(EndOverlay).GetField("instance", NonPubStat);

        public static readonly FieldInfo DirectorSpawner = typeof(RunDirector).GetField("spawner", NonPubInst);

        public static void SetMoveVector(Vector2 dir)
        {
            if (SetJoyMove == null) return;
            if (dir.sqrMagnitude > 1f) dir = dir.normalized;
            SetJoyMove.Invoke(null, new object[] { dir });
        }

        public static bool CanClickGuard(FieldInfo guardField, object owner, float minDelay)
        {
            if (guardField == null || owner == null) return true;
            var g = (UiFlatKit.ChoiceInputGuard)guardField.GetValue(owner);
            return g.CanClick(minDelay);
        }

        public static EnemyAI FindAliveBoss()
        {
            var list = EnemyAI.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e != null && e.IsAlive && e.Rank == EnemyRank.Boss) return e;
            }
            return null;
        }
    }
}
