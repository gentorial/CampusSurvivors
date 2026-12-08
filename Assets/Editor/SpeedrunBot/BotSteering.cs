using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Campus.EditorTools.SpeedrunBot
{
    /// <summary>
    /// 宏观 Any% 路线决策 + 24 方向 TAS 级避弹/避障/激光/电缆槽局部控制器。
    /// </summary>
    internal sealed class BotSteering
    {
        private static readonly Rect KtxLeftCable = new Rect(-13.2f, -1.1f, 9.7f, 2.2f);
        private static readonly Rect KtxRightCable = new Rect(3.5f, -1.1f, 9.7f, 2.2f);
        private static readonly Vector2[] SampleDirs = BuildSampleDirs(24);

        private readonly BotConfig cfg;
        private readonly BotNavigation nav;

        private readonly List<(Vector2 pos, Vector2 vel, float rad)> bullets = new List<(Vector2, Vector2, float)>(64);
        private readonly List<(Vector2 pos, float rad)> zones = new List<(Vector2, float)>(32);
        private readonly List<(Vector2 origin, Vector2 dir)> lasers = new List<(Vector2, Vector2)>(4);
        private readonly List<Vector2> carts = new List<Vector2>(4);
        private readonly List<Vector2> petals = new List<Vector2>(16);
        private readonly List<Vector2> tspPoints = new List<Vector2>(16);
        private readonly List<float> stationRads = new List<float>(4);

        private Vector2 lastMoveDir;
        private float orbitSign = 1f;
        private float nextOrbitFlipAt;
        private Vector2 stuckCheckPos;
        private float stuckCheckAt;
        private float unstuckUntil;
        private Vector2 unstuckDir;

        public BotSteering(BotConfig cfg, BotNavigation nav)
        {
            this.cfg = cfg;
            this.nav = nav;
        }

        public void Reset()
        {
            lastMoveDir = Vector2.zero;
            orbitSign = 1f;
            nextOrbitFlipAt = 0f;
            stuckCheckAt = 0f;
            unstuckUntil = 0f;
        }

        public void OnMapChanged(Vector2 playerPos)
        {
            nav.InvalidatePath();
            stuckCheckAt = Time.time + 1.5f;
            stuckCheckPos = playerPos;
        }

        public Vector2 ComputeMove(MapManager mapMgr, PlayerController player, float timeInMap)
        {
            Vector2 pos = player.Position;
            string mapId = mapMgr.CurrentMapId ?? "";
            float hpRatio = player.MaxHealth > 0f ? player.Health / player.MaxHealth : 1f;

            if (mapMgr.CurrentMap != null)
            {
                nav.EnsureGrid(mapId, player.Radius + 0.06f);
            }

            if (Time.time >= nextOrbitFlipAt)
            {
                nextOrbitFlipAt = Time.time + 5.5f;
                if (Random.value < 0.35f) orbitSign = -orbitSign;
            }

            if (Time.time >= stuckCheckAt)
            {
                stuckCheckAt = Time.time + 1.2f;
                if ((pos - stuckCheckPos).sqrMagnitude < 0.35f * 0.35f && !IsCalibratingStation(mapId, pos))
                {
                    unstuckUntil = Time.time + 0.45f;
                    orbitSign = -orbitSign;
                    unstuckDir = SampleDirs[Random.Range(0, SampleDirs.Length)];
                    nav.InvalidatePath();
                }
                stuckCheckPos = pos;
            }

            RefreshHazards(mapId);

            Vector2 goal = pos;
            bool usePath = true;
            bool allowStandStill = false;
            float goalWeight = 1.9f;
            float mobDodgeWeight = hpRatio < 0.40f ? 2.5f : (hpRatio < 0.65f ? 1.65f : 1.05f);
            // BOSS 本体接触始终保持严格保护，不因踩地砖/凑短手副武器而贴脸暴毙
            float bossBodyWeight = hpRatio < 0.50f ? 2.8f : 1.9f;
            float xpPullWeight = 0.28f;
            bool aggressive = hpRatio >= 0.55f;

            var aliveBoss = BotReflect.FindAliveBoss();
            bool mapDefeated = RunProgress.IsDefeated(mapId);

            if (Time.time < unstuckUntil)
            {
                goal = pos + unstuckDir * 4f;
                usePath = false;
                goalWeight = 2.0f;
            }
            else if (mapId == "sakura_avenue")
            {
                if (mapDefeated)
                {
                    goal = GetPortalGoal(mapMgr, "guo_moruo_plaza", pos);
                    goalWeight = 3.2f;
                    xpPullWeight = 0.02f;
                }
                else if (aliveBoss != null)
                {
                    // 期中考试本体无敌，杀 100 只怪必死：追最密集小怪群，绝不堵死 35 只刷怪上限
                    goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive));
                    usePath = false;
                    goalWeight = 1.9f;
                    xpPullWeight = 0.55f;
                }
                else if (TryGetTspZone(pos, GetPortalGoal(mapMgr, "guo_moruo_plaza", pos), out Vector2 zPt))
                {
                    goal = zPt;
                    goalWeight = 3.4f;
                    xpPullWeight = 0.08f;
                    mobDodgeWeight *= 0.7f;
                }
                else
                {
                    goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive));
                    usePath = false;
                }
            }
            else if (mapId == "guo_moruo_plaza")
            {
                if (mapDefeated)
                {
                    // 最短借道：直奔 sports_field（仅 ~10m 直线即达 canteen 门）
                    goal = GetPortalGoal(mapMgr, "sports_field", pos);
                    goalWeight = 3.2f;
                    xpPullWeight = 0.02f;
                }
                else if (aliveBoss != null)
                {
                    var sb = aliveBoss.GetComponent<StatueBoss>();
                    if (sb != null && TryGetTspStatueTile(sb, pos, aliveBoss.Position, out Vector2 tilePt))
                    {
                        // 踩地砖破无敌：放宽普通小怪回避，但保持对雕像本体的碰撞回避！
                        goal = tilePt;
                        goalWeight = 3.8f;
                        xpPullWeight = 0.0f;
                        mobDodgeWeight *= hpRatio > 0.45f ? 0.65f : 1.0f;
                    }
                    else
                    {
                        float r = GetEngageRadius(aliveBoss.Radius, aggressive);
                        goal = ComputeOrbitGoal(pos, aliveBoss.Position, r);
                        usePath = false;
                        goalWeight = 2.3f;
                        xpPullWeight = 0.2f;
                    }
                }
                else
                {
                    var stData = BotReflect.StatueData?.GetValue(null) as MapStatue;
                    var stInst = BotReflect.StatueInst?.GetValue(null) as StatueMechanic;
                    float cdUntil = (stInst != null && BotReflect.StatueCooldownUntil != null)
                        ? (float)BotReflect.StatueCooldownUntil.GetValue(stInst)
                        : 0f;

                    if (stData != null)
                    {
                        Vector2 stCenter = new Vector2(stData.x, stData.y + 0.6f);
                        float remain = cdUntil - Time.time;
                        if (remain <= 0.45f)
                        {
                            goal = stCenter;
                            goalWeight = 3.6f;
                            xpPullWeight = 0.0f;
                            mobDodgeWeight *= 0.65f;
                        }
                        else if (remain <= 1.8f)
                        {
                            Vector2 dir = (pos - stCenter).sqrMagnitude > 0.01f ? (pos - stCenter).normalized : Vector2.down;
                            goal = stCenter + dir * (stData.radius + 1.2f);
                            goalWeight = 2.5f;
                            xpPullWeight = 0.2f;
                        }
                        else
                        {
                            goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive), stCenter, 7.5f);
                            usePath = false;
                            goalWeight = 1.6f;
                            xpPullWeight = 0.7f;
                        }
                    }
                }
            }
            else if (mapId == "sports_field")
            {
                if (cfg.Route == "canteen")
                {
                    goal = GetPortalGoal(mapMgr, "canteen", pos);
                    goalWeight = 3.6f;
                    xpPullWeight = 0.0f;
                    mobDodgeWeight *= 0.7f;
                }
                else if (mapDefeated)
                {
                    goal = GetPortalGoal(mapMgr, "ktx_lab", pos);
                    goalWeight = 3.2f;
                    xpPullWeight = 0.02f;
                }
                else if (aliveBoss != null)
                {
                    goal = ComputeSoccerGoal(mapMgr.CurrentMap, pos, aliveBoss, aggressive);
                    usePath = false;
                    goalWeight = 2.0f;
                }
                else if (mapMgr.CurrentMap?.track != null)
                {
                    goal = ComputeTrackLapGoal(mapMgr.CurrentMap.track, pos);
                    usePath = false;
                    goalWeight = 2.8f;
                }
            }
            else if (mapId == "water_hall")
            {
                goal = GetPortalGoal(mapMgr, RunProgress.CanEnter("canteen") ? "canteen" : "guo_moruo_plaza", pos);
                goalWeight = 3.2f;
            }
            else if (mapId == "canteen")
            {
                if (mapDefeated)
                {
                    goal = GetPortalGoal(mapMgr, "ktx_lab", pos);
                    goalWeight = 3.4f;
                    xpPullWeight = 0.02f;
                }
                else if (aliveBoss != null)
                {
                    goal = ComputeOrbitGoal(pos, aliveBoss.Position, GetEngageRadius(aliveBoss.Radius, aggressive));
                    usePath = false;
                    goalWeight = 2.2f;
                    xpPullWeight = 0.18f;
                    mobDodgeWeight *= 1.2f;
                }
                else if (timeInMap < cfg.FarmCanteenSec)
                {
                    goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive));
                    usePath = false;
                    goalWeight = 1.5f;
                    xpPullWeight = 0.85f;
                }
                else if (TryGetTspZone(pos, GetPortalGoal(mapMgr, "ktx_lab", pos), out Vector2 tablePt))
                {
                    goal = tablePt;
                    goalWeight = 3.4f;
                    xpPullWeight = 0.08f;
                    mobDodgeWeight *= 0.75f;
                }
                else
                {
                    goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive));
                    usePath = false;
                }
            }
            else if (mapId == "ktx_lab")
            {
                if (aliveBoss != null)
                {
                    var ktx = aliveBoss.GetComponent<KtxBoss>();
                    int stage = (ktx != null && BotReflect.KtxBossStage != null) ? (int)BotReflect.KtxBossStage.GetValue(ktx) : 1;
                    bool trans = ktx != null && BotReflect.KtxBossTransitioning != null && (bool)BotReflect.KtxBossTransitioning.GetValue(ktx);

                    if (trans)
                    {
                        goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive));
                        usePath = false;
                        goalWeight = 1.4f;
                        xpPullWeight = 1.3f;
                    }
                    else if (stage == 2)
                    {
                        // KTX P2：距中心 <= 3.8m 贴核触发 ×1.40 易伤（外圈 ×0.40）
                        float desiredR = Mathf.Clamp(GetEngageRadius(aliveBoss.Radius, aggressive), aliveBoss.Radius + 1.0f, 3.35f);
                        goal = ComputeOrbitGoal(pos, aliveBoss.Position, desiredR);
                        usePath = false;
                        goalWeight = 2.5f;
                        xpPullWeight = 0.1f;
                        mobDodgeWeight *= 1.25f;
                    }
                    else
                    {
                        float desiredR = Mathf.Clamp(GetEngageRadius(aliveBoss.Radius, aggressive), aliveBoss.Radius + 1.2f, 4.8f);
                        goal = ComputeOrbitGoal(pos, aliveBoss.Position, desiredR);
                        usePath = false;
                        goalWeight = 2.1f;
                        xpPullWeight = 0.12f;
                        mobDodgeWeight *= 1.35f;
                    }
                }
                else if (timeInMap < cfg.FarmKtxSec)
                {
                    goal = PickMobClusterGoal(pos, GetEngageRadius(0.45f, aggressive));
                    usePath = false;
                    goalWeight = 1.5f;
                    xpPullWeight = 0.9f;
                }
                else if (TryGetTspDiagnosticStation(pos, out Vector2 stPos, out float stRad))
                {
                    goal = stPos;
                    if (Vector2.Distance(pos, stPos) <= stRad * 0.78f)
                    {
                        usePath = false;
                        allowStandStill = true;
                        goalWeight = 2.8f;
                    }
                    else
                    {
                        goalWeight = 3.4f;
                    }
                    xpPullWeight = 0.05f;
                }
            }

            if (hpRatio < 0.65f && petals.Count > 0)
            {
                Vector2 nearPetal = petals[0];
                float bestD2 = (nearPetal - pos).sqrMagnitude;
                for (int i = 1; i < petals.Count; i++)
                {
                    float d2 = (petals[i] - pos).sqrMagnitude;
                    if (d2 < bestD2) { bestD2 = d2; nearPetal = petals[i]; }
                }
                if (bestD2 < 64f)
                {
                    goal = nearPetal;
                    usePath = false;
                    goalWeight = 2.4f;
                }
            }

            Vector2 pathDir;
            if (usePath)
            {
                Vector2 toWp = nav.ResolveWaypoint(pos, goal) - pos;
                pathDir = toWp.sqrMagnitude > 0.04f ? toWp.normalized : Vector2.zero;
            }
            else
            {
                Vector2 toGoal = goal - pos;
                pathDir = toGoal.sqrMagnitude > 0.09f ? toGoal.normalized : Vector2.zero;
            }

            Vector2 xpDir = ComputeXpPull(pos);
            float speed = Mathf.Max(2f, player.CurrentMoveSpeed);
            float pRad = player.Radius;
            const float lookDt = 0.22f;
            int cablePhase = (mapId == "ktx_lab" && BotReflect.KtxMechInst?.GetValue(null) is KtxLabMechanic km && BotReflect.KtxMechCablePhase != null)
                ? (int)BotReflect.KtxMechCablePhase.GetValue(km)
                : 0;

            Vector2 bestDir = pathDir;
            float bestScore = float.NegativeInfinity;

            for (int i = allowStandStill ? -1 : 0; i < SampleDirs.Length; i++)
            {
                Vector2 dir = i < 0 ? Vector2.zero : SampleDirs[i];
                Vector2 next = pos + dir * (speed * lookDt);

                float sc = 0f;
                if (dir != Vector2.zero)
                {
                    if (pathDir != Vector2.zero) sc += Vector2.Dot(dir, pathDir) * goalWeight;
                    if (xpDir != Vector2.zero) sc += Vector2.Dot(dir, xpDir) * xpPullWeight;
                    if (lastMoveDir != Vector2.zero) sc += Vector2.Dot(dir, lastMoveDir) * 0.14f;

                    if (!MapCollision.IsWalkable(pos + dir * (speed * 0.10f), pRad, true))
                        sc -= 6.5f;
                    else if (!MapCollision.IsWalkable(next, pRad, true))
                        sc -= 2.8f;
                }
                else
                {
                    sc += 0.9f;
                }

                sc -= EvaluateHazard(pos, dir, speed, pRad, lookDt, cablePhase, mapId, mobDodgeWeight, bossBodyWeight);

                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestDir = dir;
                }
            }

            lastMoveDir = bestDir;
            return bestDir;
        }

        private float EvaluateHazard(
            Vector2 pos, Vector2 dir, float speed, float pRad, float lookDt,
            int cablePhase, string mapId, float mobWeight, float bossWeight)
        {
            Vector2 vel = dir * speed;
            Vector2 next = pos + vel * lookDt;
            float danger = 0f;

            // 1) 敌人接触回避（BOSS 与小怪分开加权，防止贴脸暴毙）
            var enemies = EnemyAI.Active;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || !e.IsAlive) continue;
                bool isBoss = e.Rank == EnemyRank.Boss;
                Vector2 ep = e.Position;
                float safe = pRad + e.Radius + (isBoss ? 0.92f : 0.42f);
                float dx = next.x - ep.x;
                float dy = next.y - ep.y;
                float d2 = dx * dx + dy * dy;
                float pad = isBoss ? 1.35f : 1.1f;
                float checkR = safe + pad;
                if (d2 >= checkR * checkR) continue;

                float d = Mathf.Sqrt(d2);
                float w = isBoss ? bossWeight : mobWeight;
                if (d < safe)
                {
                    float pen = (safe - d) / Mathf.Max(0.2f, safe);
                    danger += (isBoss ? 9.5f : 5.0f) * w * (pen * pen + pen);
                }
                else
                {
                    float t = 1f - (d - safe) / pad;
                    danger += (isBoss ? 0.55f : 0.32f) * w * t * t;
                }
            }

            // 2) 敌方弹幕 CPA（未来 0.48s 最近距离）
            for (int i = 0; i < bullets.Count; i++)
            {
                var b = bullets[i];
                Vector2 relP = pos - b.pos;
                if (relP.sqrMagnitude > 144f) continue;

                Vector2 relV = vel - b.vel;
                float rv2 = relV.sqrMagnitude;
                float tBest = rv2 > 0.001f ? Mathf.Clamp(-Vector2.Dot(relP, relV) / rv2, 0f, 0.48f) : 0f;
                Vector2 closest = relP + relV * tBest;
                float hitR = pRad + b.rad + 0.44f;
                float d2 = closest.sqrMagnitude;
                if (d2 < hitR * hitR)
                {
                    float d = Mathf.Sqrt(d2);
                    float pen = (hitR - d) / hitR;
                    float urgency = 1.4f - tBest * 1.4f;
                    danger += 9.8f * mobWeight * urgency * (pen + pen * pen);
                }
            }

            // 3) 地面持续危害与地刺预警
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                float hitR = z.rad + pRad + 0.35f;
                float d2 = (next - z.pos).sqrMagnitude;
                if (d2 < hitR * hitR)
                {
                    float d = Mathf.Sqrt(d2);
                    danger += 6.8f * mobWeight * ((hitR - d) / hitR + 0.35f);
                }
            }

            // 4) 樱花大道电瓶车
            for (int i = 0; i < carts.Count; i++)
            {
                float hitR = pRad + 1.45f;
                float d2 = (next - carts[i]).sqrMagnitude;
                if (d2 < hitR * hitR)
                {
                    danger += 8.2f * mobWeight * (hitR - Mathf.Sqrt(d2)) / hitR;
                }
            }

            // 5) KTX 高压电缆槽
            if (cablePhase >= 1 && mapId == "ktx_lab")
            {
                float mult = (cablePhase == 2 ? 12f : 7f) * Mathf.Max(1f, mobWeight);
                danger += RectDanger(next, KtxLeftCable, pRad + 0.45f) * mult;
                danger += RectDanger(next, KtxRightCable, pRad + 0.45f) * mult;
            }

            // 6) KTX 旋转激光束
            for (int i = 0; i < lasers.Count; i++)
            {
                var l = lasers[i];
                Vector2 rel = next - l.origin;
                float proj = Vector2.Dot(rel, l.dir);
                if (proj < 0.4f || proj > 16.8f) continue;

                float dist = Vector2.Distance(next, l.origin + l.dir * proj);
                float safeR = 0.58f + pRad + 1.1f;
                if (dist < safeR)
                {
                    float pen = (safeR - dist) / safeR;
                    danger += 18f * Mathf.Max(1.1f, mobWeight) * (pen + pen * pen);
                }
            }

            return danger;
        }

        /// <summary>按主力武器权重计算交战半径（绝不为了低级零配件短手副武器贴脸送死）。</summary>
        private static float GetEngageRadius(float targetRadius, bool aggressive)
        {
            float minSafe = targetRadius + (targetRadius >= 0.9f ? 1.38f : 0.92f);
            var ctl = WeaponController.Instance;
            if (ctl == null || ctl.Weapons.Count == 0) return minSafe + 0.4f;

            // 先找最强主武器权重，只把战力 >= 主武器 55% 的核心输出武器纳入距离约束
            float maxPower = 0f;
            for (int i = 0; i < ctl.Weapons.Count; i++)
            {
                var wr = ctl.Weapons[i];
                if (wr?.Source == null) continue;
                float pw = BotBuildPolicy.ScoreWeapon(wr.Source.weaponId, wr.Source.displayName, wr.Level) + wr.PartCount * 16f;
                if (pw > maxPower) maxPower = pw;
            }

            float weighted = 0f;
            float sumW = 0f;
            bool needMeleeRange = false;
            float keyMeleeRange = 2.5f;
            bool hasMultiShotCarry = false;

            for (int i = 0; i < ctl.Weapons.Count; i++)
            {
                var wr = ctl.Weapons[i];
                var cfg = wr?.Effective ?? wr?.Source;
                if (cfg == null) continue;
                float pw = BotBuildPolicy.ScoreWeapon(wr.Source.weaponId, wr.Source.displayName, wr.Level) + wr.PartCount * 16f;
                bool isCarry = pw >= maxPower * 0.55f;

                if (isCarry && (cfg.type == WeaponType.Melee || cfg.type == WeaponType.Orbit) && cfg.range >= 1.5f)
                {
                    needMeleeRange = true;
                    keyMeleeRange = Mathf.Min(keyMeleeRange, cfg.range);
                }
                if (isCarry && cfg.type == WeaponType.Barrage && cfg.count >= 3)
                {
                    hasMultiShotCarry = true;
                }

                float r = cfg.type == WeaponType.Orbit ? Mathf.Max(1.8f, cfg.range) : Mathf.Clamp(cfg.range, 1.8f, 7.2f);
                float w = pw * (isCarry ? 2f : 0.35f);
                weighted += r * w;
                sumW += w;
            }

            if (aggressive && needMeleeRange)
            {
                // MeleeSweep 判定为 distance <= range + enemy.Radius；贴到 0.72×range 既稳中又绝不贴脸撞 BOSS
                return Mathf.Clamp(targetRadius + keyMeleeRange * 0.72f, minSafe, 3.8f);
            }
            if (aggressive && hasMultiShotCarry)
            {
                return Mathf.Clamp(targetRadius + 2.0f, minSafe, 3.8f);
            }

            float avg = sumW > 0f ? weighted / sumW : 3.8f;
            return Mathf.Clamp(avg * 0.72f, minSafe + 0.3f, 5.2f);
        }

        private Vector2 ComputeOrbitGoal(Vector2 pos, Vector2 center, float desiredR)
        {
            Vector2 rel = pos - center;
            float dist = rel.magnitude;
            Vector2 radial = dist > 0.05f ? rel / dist : Vector2.down;
            Vector2 tangent = new Vector2(-radial.y * orbitSign, radial.x * orbitSign);

            float radialErr = desiredR - dist;
            Vector2 target = center + radial * desiredR + tangent * (Mathf.Abs(radialErr) > 2.0f ? 1.1f : 2.6f);

            if (!MapCollision.IsWalkable(target, 0.45f, true))
            {
                orbitSign = -orbitSign;
                target = center + radial * desiredR - tangent * 2.2f;
            }
            return target;
        }

        private Vector2 ComputeTrackLapGoal(TrackZone track, Vector2 pos)
        {
            float rx = Mathf.Lerp(track.innerX, track.outerX, 0.45f);
            float ry = Mathf.Lerp(track.innerY, track.outerY, 0.45f);
            float ang = Mathf.Atan2((pos.y - track.cy) / Mathf.Max(0.1f, ry), (pos.x - track.cx) / Mathf.Max(0.1f, rx));
            float nextAng = ang + 0.35f;
            return new Vector2(track.cx + Mathf.Cos(nextAng) * rx, track.cy + Mathf.Sin(nextAng) * ry);
        }

        private Vector2 ComputeSoccerGoal(MapData map, Vector2 pos, EnemyAI boss, bool aggressive)
        {
            if (!boss.Stunned && map?.goalZones != null && map.goalZones.Length > 0)
            {
                Vector2 gBest = map.goalZones[0].Center;
                float bestD = Vector2.Distance(boss.Position, gBest);
                for (int i = 1; i < map.goalZones.Length; i++)
                {
                    float d = Vector2.Distance(boss.Position, map.goalZones[i].Center);
                    if (d < bestD) { bestD = d; gBest = map.goalZones[i].Center; }
                }
                return gBest - (gBest - boss.Position).normalized * 0.6f;
            }
            return ComputeOrbitGoal(pos, boss.Position, GetEngageRadius(boss.Radius, aggressive));
        }

        private Vector2 PickMobClusterGoal(Vector2 pos, float preferredRange, Vector2? anchor = null, float maxAnchorDist = 999f)
        {
            var enemies = EnemyAI.Active;
            EnemyAI best = null;
            float bestScore = float.NegativeInfinity;
            int count = enemies.Count;

            for (int i = 0; i < count; i++)
            {
                var e = enemies[i];
                if (e == null || !e.IsAlive || e.Invulnerable || e.IsReviewBoss) continue;
                Vector2 ep = e.Position;
                if (anchor.HasValue && Vector2.Distance(ep, anchor.Value) > maxAnchorDist) continue;

                int neighbors = 0;
                for (int j = 0; j < count; j++)
                {
                    if (j == i) continue;
                    var o = enemies[j];
                    if (o == null || !o.IsAlive || o.Invulnerable || o.IsReviewBoss) continue;
                    if ((o.Position - ep).sqrMagnitude <= 10.24f) neighbors++;
                }

                float sc = neighbors * 1.65f - Vector2.Distance(pos, ep) + (e.Rank == EnemyRank.Elite ? 2.2f : 0f);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    best = e;
                }
            }

            if (best == null) return anchor ?? Vector2.zero;
            return ComputeOrbitGoal(pos, best.Position, Mathf.Clamp(preferredRange, 1.55f, 3.8f));
        }

        private static Vector2 ComputeXpPull(Vector2 pos)
        {
            var items = PickupItem.Active;
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it == null || !it.gameObject.activeInHierarchy) continue;
                Vector2 delta = (Vector2)it.transform.position - pos;
                float d2 = delta.sqrMagnitude;
                if (d2 < 0.04f || d2 > 64f) continue;
                float w = Mathf.Min(6f, it.XpValue * 0.08f + it.MergeCount * 0.5f) / (1f + d2 * 0.35f);
                sum += delta.normalized * w;
            }
            return sum.sqrMagnitude > 0.001f ? sum.normalized : Vector2.zero;
        }

        private static Vector2 GetPortalGoal(MapManager mapMgr, string targetMapId, Vector2 playerPos)
        {
            if (BotReflect.MapPortalsField?.GetValue(mapMgr) is List<MapPortal> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    if (p == null || p.target != targetMapId) continue;

                    bool ignore = BotReflect.MapIgnorePortal != null && (bool)BotReflect.MapIgnorePortal.GetValue(mapMgr);
                    if ((mapMgr.IsWarping || ignore) && p.Contains(playerPos))
                    {
                        Vector2 outDir = (Vector2.zero - p.area.center).normalized;
                        return p.area.center + outDir * (Mathf.Max(p.area.width, p.area.height) * 0.8f + 1.0f);
                    }
                    return p.area.center;
                }
            }
            return Vector2.zero;
        }

        private bool TryGetTspZone(Vector2 pos, Vector2 exitHint, out Vector2 best)
        {
            tspPoints.Clear();
            var zs = BotReflect.VisitZonesList?.GetValue(null) as List<TableZone>;
            var vs = BotReflect.VisitVisitedList?.GetValue(null) as List<bool>;
            if (zs != null && vs != null)
            {
                int n = Mathf.Min(zs.Count, vs.Count);
                for (int i = 0; i < n; i++)
                {
                    if (!vs[i] && zs[i] != null) tspPoints.Add(new Vector2(zs[i].x, zs[i].y));
                }
            }
            return nav.SolveTspFirst(tspPoints, pos, exitHint, 0.25f, out best);
        }

        private bool TryGetTspStatueTile(StatueBoss sb, Vector2 pos, Vector2 bossPos, out Vector2 best)
        {
            tspPoints.Clear();
            var tiles = BotReflect.StatueBossTiles?.GetValue(sb) as List<GameObject>;
            if (tiles != null)
            {
                for (int i = 0; i < tiles.Count; i++)
                {
                    var go = tiles[i];
                    if (go != null && go.activeInHierarchy) tspPoints.Add(go.transform.position);
                }
            }
            return nav.SolveTspFirst(tspPoints, pos, bossPos, 0.5f, out best);
        }

        private bool TryGetTspDiagnosticStation(Vector2 pos, out Vector2 bestPos, out float bestRad)
        {
            bestPos = pos;
            bestRad = 1.8f;
            var inst = BotReflect.KtxMechInst?.GetValue(null) as KtxLabMechanic;
            if (inst == null || !(BotReflect.KtxMechStations?.GetValue(inst) is IList stations)) return false;

            tspPoints.Clear();
            stationRads.Clear();
            for (int i = 0; i < stations.Count; i++)
            {
                var st = stations[i];
                if (st == null) continue;
                var t = st.GetType();
                if ((bool)t.GetField("Done").GetValue(st)) continue;
                var data = t.GetField("Data").GetValue(st) as DiagnosticStation;
                if (data == null) continue;
                float prog = (float)t.GetField("Progress").GetValue(st);
                if (prog > 0.25f || Vector2.Distance(pos, data.Center) <= data.r)
                {
                    bestPos = data.Center;
                    bestRad = data.r;
                    return true;
                }
                tspPoints.Add(data.Center);
                stationRads.Add(data.r);
            }

            if (!nav.SolveTspFirst(tspPoints, pos, Vector2.zero, 0.35f, out bestPos)) return false;
            for (int i = 0; i < tspPoints.Count; i++)
            {
                if ((tspPoints[i] - bestPos).sqrMagnitude < 0.01f) { bestRad = stationRads[i]; break; }
            }
            return true;
        }

        private bool IsCalibratingStation(string mapId, Vector2 pos)
        {
            return mapId == "ktx_lab"
                && TryGetTspDiagnosticStation(pos, out Vector2 sp, out float sr)
                && Vector2.Distance(pos, sp) <= sr;
        }

        private void RefreshHazards(string mapId)
        {
            bullets.Clear();
            var projs = EnemyProjectile.Active;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                Vector2 v = BotReflect.ProjVel != null ? (Vector2)BotReflect.ProjVel.GetValue(p) : Vector2.zero;
                float r = BotReflect.ProjRad != null ? (float)BotReflect.ProjRad.GetValue(p) : 0.34f;
                bullets.Add(((Vector2)p.transform.position, v, r));
            }

            zones.Clear();
            if (BotReflect.GzActive?.GetValue(null) is List<GroundZone> gzs)
            {
                for (int i = 0; i < gzs.Count; i++)
                {
                    var g = gzs[i];
                    if (g == null || !g.gameObject.activeInHierarchy) continue;
                    if (BotReflect.GzDamagesPlayer == null || !(bool)BotReflect.GzDamagesPlayer.GetValue(g)) continue;
                    float r = BotReflect.GzRadius != null ? (float)BotReflect.GzRadius.GetValue(g) : 1.5f;
                    zones.Add(((Vector2)g.transform.position, r));
                }
            }
            if (BotReflect.GsActive?.GetValue(null) is List<GroundSpike> gss)
            {
                for (int i = 0; i < gss.Count; i++)
                {
                    var s = gss[i];
                    if (s == null || !s.gameObject.activeInHierarchy) continue;
                    float r = BotReflect.GsRadius != null ? (float)BotReflect.GsRadius.GetValue(s) : 1.2f;
                    zones.Add(((Vector2)s.transform.position, r));
                }
            }

            carts.Clear();
            petals.Clear();
            var mm = MapMechanics.Instance;
            if (mm != null && mapId == "sakura_avenue")
            {
                if (BotReflect.MechCarts?.GetValue(mm) is IList cList)
                {
                    for (int i = 0; i < cList.Count; i++)
                    {
                        var go = cList[i]?.GetType().GetField("Go")?.GetValue(cList[i]) as GameObject;
                        if (go != null && go.activeInHierarchy) carts.Add(go.transform.position);
                    }
                }
                if (BotReflect.MechPetals?.GetValue(mm) is IList pList)
                {
                    for (int i = 0; i < pList.Count; i++)
                    {
                        var go = pList[i]?.GetType().GetField("Go")?.GetValue(pList[i]) as GameObject;
                        if (go != null && go.activeInHierarchy) petals.Add(go.transform.position);
                    }
                }
            }

            lasers.Clear();
            if (mapId == "ktx_lab")
            {
                var boss = BotReflect.FindAliveBoss();
                var ktx = boss != null ? boss.GetComponent<KtxBoss>() : null;
                if (ktx != null && BotReflect.KtxBossBeams?.GetValue(ktx) is SpriteRenderer[] bars)
                {
                    Vector2 origin = boss.Position;
                    for (int i = 0; i < bars.Length; i++)
                    {
                        var sr = bars[i];
                        if (sr == null || !sr.gameObject.activeSelf) continue;
                        Vector2 d = sr.transform.right;
                        if (d.sqrMagnitude > 0.001f) lasers.Add((origin, d.normalized));
                    }
                }
            }
        }

        private static float RectDanger(Vector2 p, Rect r, float pad)
        {
            float dx = Mathf.Max(r.xMin - pad - p.x, 0f, p.x - (r.xMax + pad));
            float dy = Mathf.Max(r.yMin - pad - p.y, 0f, p.y - (r.yMax + pad));
            if (dx > 0f || dy > 0f) return 0f;
            float inX = Mathf.Min(p.x - (r.xMin - pad), (r.xMax + pad) - p.x);
            float inY = Mathf.Min(p.y - (r.yMin - pad), (r.yMax + pad) - p.y);
            return Mathf.Clamp01(Mathf.Min(inX, inY) / (r.height * 0.5f + pad)) + 0.35f;
        }

        private static Vector2[] BuildSampleDirs(int count)
        {
            var arr = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float a = i * (Mathf.PI * 2f / count);
                arr[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return arr;
        }
    }
}
