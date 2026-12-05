using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 难度 Ⅳ 终极 BOSS：「KTX · 科大一环」（大型反场箍缩磁约束聚变实验装置）。
    ///
    /// 三阶段机制（基于真实工程结构与物理原型，65% / 30% 双锁血防秒杀）：
    ///   · P1（100%–65%）磁约束稳态：双束旋转诊断激光 + 纵场交错等离子弹幕 + 召唤失控等离子团
    ///   · P2（65%–30%）双 C 开合检修形态：左右裂开暴露中央金色等离子核；
    ///       外圈远程输出受双 C 装甲保护（×0.40），钻入中心间隙贴核输出触发易伤（×1.40）；
    ///       周期释放双 C 电弧夹击墙与左右脉冲电容柜齐射。
    ///   · P3（30%–0%）反场箍缩（RFP）磁极翻转：双 C 合龙过载，每 7s 在「向心箍缩引力」与
    ///       「反场爆破斥力+环形冲击波」间切换，并升级为三束 120° 高速旋转激光。
    /// </summary>
    [DefaultExecutionOrder(1400)]
    public sealed class KtxBoss : BossAttachmentBase
    {
        private const string BossId = "Enemy_F_BOSS_001";
        private const string SummonId = "Enemy_F_A_002";

        private const float Phase2Threshold = 0.65f;
        private const float Phase3Threshold = 0.30f;
        private const float TransitionInvulnSeconds = 5.0f;

        private const float P2OuterDamageScale = 0.40f;
        private const float P2CoreDamageScale = 1.40f;
        private const float P2CoreWindowRadius = 3.8f;

        private const float BeamLength = 16.5f;
        private const float BeamHalfWidth = 0.58f;
        private const float BeamDamage = 18f;
        private const float BeamHitInterval = 0.28f;

        private const float MagneticFlipInterval = 7.0f;
        private const float MagneticPullSpeed = 1.65f;

        private static readonly List<EnemyProjectile> BulletBuffer = new List<EnemyProjectile>(64);

        private int stage = 1;
        private bool transitioning;

        // 技能冷却
        private float nextLaserAt;
        private float nextVolleyAt;
        private float nextArcWallAt;
        private float nextCapacitorAt;

        // 旋转激光状态
        private bool laserRunning;
        private readonly SpriteRenderer[] beamBars = new SpriteRenderer[3];
        private float nextBeamHitAt;

        // P2 双 C 裂开视觉与核芯
        private GameObject splitRoot;
        private Transform leftC;
        private Transform rightC;
        private SpriteRenderer coreDisc;
        private SpriteRenderer coreRing;
        private SpriteRenderer mainVisualSr;

        // P3 磁极翻转状态
        private float nextFlipAt;
        private bool inwardPull = true;
        private SpriteRenderer fieldRing;

        public static void Attach(EnemyAI enemy)
        {
            if (enemy == null || enemy.Config == null || enemy.Config.enemyId != BossId) return;
            if (enemy.GetComponent<KtxBoss>() != null) return;

            var fx = enemy.gameObject.AddComponent<KtxBoss>();
            fx.BindBoss(enemy);
            fx.Setup();
            Sfx.Play(Sfx.BossSpawn, 0.85f, 0.02f);
        }

        private void Setup()
        {
            stage = 1;
            transitioning = false;
            boss.MinHealthFloor = boss.MaxHealth * Phase2Threshold;
            boss.IncomingDamageScale = 1f;

            var visTf = transform.Find("Visual");
            if (visTf != null) mainVisualSr = visTf.GetComponent<SpriteRenderer>();

            BuildVisuals();

            float now = Time.time;
            nextLaserAt = now + 4.2f;
            nextVolleyAt = now + 2.4f;
            nextArcWallAt = now + 5.0f;
            nextCapacitorAt = now + 6.5f;
        }

        private void BuildVisuals()
        {
            // 三条复用激光束（P1 用 2 条，P3 用 3 条）
            for (int i = 0; i < beamBars.Length; i++)
            {
                var go = new GameObject("KtxBeam_" + i);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Square;
                sr.sortingOrder = 1195;
                sr.color = new Color(0.65f, 0.35f, 1f, 0.85f);
                go.SetActive(false);
                TrackHazard(go);
                beamBars[i] = sr;
            }

            // P2 双 C 护甲壳 + 暴露核心
            splitRoot = new GameObject("KtxSplitVisual");
            TrackHazard(splitRoot);

            leftC = CreateCShell(splitRoot.transform, "LeftC", new Vector3(-4.5f, 0f, 0f));
            rightC = CreateCShell(splitRoot.transform, "RightC", new Vector3(4.5f, 0f, 0f));

            var coreGo = new GameObject("PlasmaCore");
            coreGo.transform.SetParent(splitRoot.transform, false);
            coreDisc = coreGo.AddComponent<SpriteRenderer>();
            coreDisc.sprite = SpriteFactory.Circle;
            coreDisc.sortingOrder = 1188;
            coreDisc.color = new Color(1f, 0.82f, 0.28f, 0.92f);
            ScaleToDiameter(coreDisc, 2.6f);

            var ringGo = new GameObject("CoreWindowRing");
            ringGo.transform.SetParent(splitRoot.transform, false);
            coreRing = ringGo.AddComponent<SpriteRenderer>();
            coreRing.sprite = SpriteFactory.Ring;
            coreRing.sortingOrder = 1186;
            coreRing.color = new Color(1f, 0.88f, 0.40f, 0.55f);
            ScaleToDiameter(coreRing, P2CoreWindowRadius * 2f);

            splitRoot.SetActive(false);

            // P3 反场磁力指示环
            var fieldGo = new GameObject("RfpFieldRing");
            fieldRing = fieldGo.AddComponent<SpriteRenderer>();
            fieldRing.sprite = SpriteFactory.Ring;
            fieldRing.sortingOrder = 1180;
            fieldRing.color = new Color(0.32f, 0.78f, 1f, 0.55f);
            ScaleToDiameter(fieldRing, 9.5f);
            fieldGo.SetActive(false);
            TrackHazard(fieldGo);
        }

        private static Transform CreateCShell(Transform parent, string name, Vector3 localPos)
        {
            var shell = new GameObject(name);
            shell.transform.SetParent(parent, false);
            shell.transform.localPosition = localPos;

            // 银灰不锈钢外框架
            var frame = new GameObject("SteelFrame").AddComponent<SpriteRenderer>();
            frame.transform.SetParent(shell.transform, false);
            frame.sprite = SpriteFactory.Square;
            frame.sortingOrder = 1189;
            frame.color = new Color(0.76f, 0.80f, 0.84f, 0.95f);
            ScaleBox(frame, 2.45f, 6.4f);

            // 正红 TF 纵场线圈主体（实景 KTX 标志红）
            var body = new GameObject("RedTFCoils").AddComponent<SpriteRenderer>();
            body.transform.SetParent(shell.transform, false);
            body.sprite = SpriteFactory.Square;
            body.sortingOrder = 1190;
            body.color = new Color(0.83f, 0.19f, 0.15f, 0.96f);
            ScaleBox(body, 1.95f, 5.4f);

            // 宝蓝 EQ 平衡场水平环带
            var blueBand = new GameObject("BlueEQBand").AddComponent<SpriteRenderer>();
            blueBand.transform.SetParent(shell.transform, false);
            blueBand.sprite = SpriteFactory.Square;
            blueBand.sortingOrder = 1191;
            blueBand.color = new Color(0.14f, 0.48f, 0.78f, 0.96f);
            ScaleBox(blueBand, 2.20f, 1.25f);

            // 亮安全黄 OH 欧姆环上下饰条
            var yellowTop = new GameObject("YellowOHTop").AddComponent<SpriteRenderer>();
            yellowTop.transform.SetParent(shell.transform, false);
            yellowTop.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            yellowTop.sprite = SpriteFactory.Square;
            yellowTop.sortingOrder = 1192;
            yellowTop.color = new Color(0.93f, 0.81f, 0.12f, 0.96f);
            ScaleBox(yellowTop, 2.30f, 0.45f);

            var yellowBot = new GameObject("YellowOHBot").AddComponent<SpriteRenderer>();
            yellowBot.transform.SetParent(shell.transform, false);
            yellowBot.transform.localPosition = new Vector3(0f, -2.35f, 0f);
            yellowBot.sprite = SpriteFactory.Square;
            yellowBot.sortingOrder = 1192;
            yellowBot.color = new Color(0.93f, 0.81f, 0.12f, 0.96f);
            ScaleBox(yellowBot, 2.30f, 0.45f);

            return shell.transform;
        }

        private static void ScaleToDiameter(SpriteRenderer sr, float diameter)
        {
            if (sr == null || sr.sprite == null) return;
            var b = sr.sprite.bounds.size;
            float maxSide = Mathf.Max(0.001f, Mathf.Max(b.x, b.y));
            sr.transform.localScale = Vector3.one * (diameter / maxSide);
        }

        private static void ScaleBox(SpriteRenderer sr, float w, float h)
        {
            if (sr == null || sr.sprite == null) return;
            var b = sr.sprite.bounds.size;
            float sx = b.x > 0.001f ? w / b.x : w;
            float sy = b.y > 0.001f ? h / b.y : h;
            sr.transform.localScale = new Vector3(sx, sy, 1f);
        }

        public override void OnEnemyDespawn()
        {
            RestoreBossState();
            base.OnEnemyDespawn();
        }

        protected override void OnDestroy()
        {
            RestoreBossState();
            base.OnDestroy();
        }

        private void RestoreBossState()
        {
            if (boss != null)
            {
                boss.Invulnerable = false;
                boss.MinHealthFloor = 0f;
                boss.IncomingDamageScale = 1f;
            }

            if (mainVisualSr != null)
            {
                var c = mainVisualSr.color;
                c.a = 1f;
                mainVisualSr.color = c;
            }
        }

        private void Update()
        {
            if (boss == null || !boss.IsAlive) return;

            PruneHazards();

            // 锚定大厅中央基座（允许轻微悬浮律动）
            Vector2 anchor = new Vector2(0f, Mathf.Sin(Time.time * 1.4f) * 0.35f);
            boss.transform.position = Vector3.Lerp(boss.transform.position, anchor, Time.deltaTime * 4f);

            // 血线锁血转阶段检测
            float ratio = boss.HealthRatio;
            if (!transitioning && stage == 1 && ratio <= Phase2Threshold + 0.002f)
            {
                StartCoroutine(EnterPhase2Routine());
                return;
            }

            if (!transitioning && stage == 2 && ratio <= Phase3Threshold + 0.002f)
            {
                StartCoroutine(EnterPhase3Routine());
                return;
            }

            if (transitioning) return;

            if (stage == 2) UpdatePhase2VisualAndExposure();
            if (stage == 3) UpdatePhase3MagneticField();

            if (!CanAct()) return;

            float now = Time.time;

            if (stage == 1)
            {
                if (!laserRunning && now >= nextLaserAt)
                {
                    nextLaserAt = now + 11.0f;
                    StartCoroutine(RotatingLaserRoutine(2, 38f, 5.0f));
                }
                else if (now >= nextVolleyAt)
                {
                    nextVolleyAt = now + 7.5f;
                    FireToroidalVolley(12, 2);
                }
            }
            else if (stage == 2)
            {
                if (now >= nextArcWallAt)
                {
                    nextArcWallAt = now + 9.5f;
                    StartCoroutine(TwinCArcClampRoutine());
                }

                if (now >= nextCapacitorAt)
                {
                    nextCapacitorAt = now + 8.0f;
                    FireCapacitorSalvo();
                }
            }
            else
            {
                if (!laserRunning && now >= nextLaserAt)
                {
                    nextLaserAt = now + 10.0f;
                    StartCoroutine(RotatingLaserRoutine(3, 45f, 5.2f));
                }

                if (now >= nextVolleyAt)
                {
                    nextVolleyAt = now + 6.5f;
                    FireToroidalVolley(14, 1);
                }
            }
        }

        // ══════════════════ 转阶段演出 ══════════════════

        private IEnumerator EnterPhase2Routine()
        {
            transitioning = true;
            HideBeams();
            laserRunning = false;

            boss.Invulnerable = true;
            boss.IncomingDamageScale = 1f;
            ClearNearbyEnemyBullets();
            PushPlayerBack(5.0f);

            MapManager.Instance?.ShowToast("双 C 真空室解锁——钻入核心间隙击破等离子核！", 3.6f, 40f);
            FxKit.Ring(boss.Position, 6.2f, new Color(1f, 0.78f, 0.25f), Color.white, 1.0f);
            Sfx.Play(Sfx.BossWave, 0.8f, 0.02f);

            yield return new WaitForSeconds(TransitionInvulnSeconds);

            if (boss == null || !boss.IsAlive) yield break;

            stage = 2;
            boss.MinHealthFloor = boss.MaxHealth * Phase3Threshold;
            boss.Invulnerable = false;
            transitioning = false;

            if (splitRoot != null)
            {
                splitRoot.transform.position = boss.Position;
                splitRoot.SetActive(true);
            }

            if (mainVisualSr != null)
            {
                var c = mainVisualSr.color;
                c.a = 0.25f;
                mainVisualSr.color = c;
            }

            float now = Time.time;
            nextArcWallAt = now + 2.4f;
            nextCapacitorAt = now + 4.2f;
        }

        private IEnumerator EnterPhase3Routine()
        {
            transitioning = true;
            HideBeams();
            laserRunning = false;

            boss.Invulnerable = true;
            boss.IncomingDamageScale = 1f;
            ClearNearbyEnemyBullets();
            PushPlayerBack(6.0f);

            if (splitRoot != null) splitRoot.SetActive(false);
            if (mainVisualSr != null)
            {
                var c = mainVisualSr.color;
                c.a = 1f;
                mainVisualSr.color = c;
            }

            MapManager.Instance?.ShowToast("双 C 合龙！反场箍缩过载——警惕磁极吸推翻转！", 3.8f, 40f);
            FxKit.Ring(boss.Position, 8.0f, new Color(1f, 0.35f, 0.65f), Color.white, 1.1f);
            Sfx.Play(Sfx.BossSpawn, 0.85f, 0.02f);

            yield return new WaitForSeconds(TransitionInvulnSeconds);

            if (boss == null || !boss.IsAlive) yield break;

            stage = 3;
            boss.MinHealthFloor = 0f;
            boss.Invulnerable = false;
            transitioning = false;

            inwardPull = true;
            nextFlipAt = Time.time + MagneticFlipInterval;
            if (fieldRing != null) fieldRing.gameObject.SetActive(true);

            nextLaserAt = Time.time + 2.5f;
            nextVolleyAt = Time.time + 4.5f;
        }

        // ══════════════════ P1 / P3 旋转诊断激光 ══════════════════

        private IEnumerator RotatingLaserRoutine(int count, float degPerSec, float duration)
        {
            laserRunning = true;
            float baseAngle = Random.Range(0f, 360f);
            float dirSign = Random.value < 0.5f ? 1f : -1f;

            // 1.8s 预警细线
            float warnLeft = 1.8f;
            while (warnLeft > 0f)
            {
                if (boss == null || !boss.IsAlive || transitioning)
                {
                    HideBeams();
                    laserRunning = false;
                    yield break;
                }

                float flash = 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 14f));
                UpdateBeamVisuals(count, baseAngle, 0.22f, new Color(1f, 0.42f, 0.72f, flash));
                warnLeft -= Time.deltaTime;
                yield return null;
            }

            Sfx.Play(Sfx.BossCharge, 0.75f, 0.03f);

            // 旋转扫射
            float activeLeft = duration;
            while (activeLeft > 0f)
            {
                if (boss == null || !boss.IsAlive || transitioning)
                {
                    HideBeams();
                    laserRunning = false;
                    yield break;
                }

                baseAngle += dirSign * degPerSec * Time.deltaTime;
                Color beamCol = stage >= 3
                    ? new Color(1f, 0.35f, 0.55f, 0.92f)
                    : new Color(0.55f, 0.85f, 1f, 0.90f);

                UpdateBeamVisuals(count, baseAngle, BeamHalfWidth * 2f, beamCol);
                CheckBeamHit(count, baseAngle);

                activeLeft -= Time.deltaTime;
                yield return null;
            }

            HideBeams();
            laserRunning = false;
        }

        private void UpdateBeamVisuals(int count, float baseAngleDeg, float width, Color color)
        {
            Vector2 origin = boss.Position;

            for (int i = 0; i < beamBars.Length; i++)
            {
                var sr = beamBars[i];
                if (sr == null) continue;

                bool show = i < count;
                sr.gameObject.SetActive(show);
                if (!show) continue;

                float ang = baseAngleDeg + (360f / count) * i;
                float rad = ang * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

                sr.transform.position = origin + dir * (BeamLength * 0.5f);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, ang);
                ScaleBox(sr, BeamLength, width);
                sr.color = color;
            }
        }

        private void CheckBeamHit(int count, float baseAngleDeg)
        {
            if (Time.time < nextBeamHitAt) return;

            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            Vector2 origin = boss.Position;
            Vector2 rel = player.Position - origin;
            float hitThreshold = BeamHalfWidth + player.Radius;

            for (int i = 0; i < count; i++)
            {
                float rad = (baseAngleDeg + (360f / count) * i) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                float proj = Vector2.Dot(rel, dir);
                if (proj < 0.8f || proj > BeamLength) continue;

                Vector2 closest = origin + dir * proj;
                if ((player.Position - closest).sqrMagnitude <= hitThreshold * hitThreshold)
                {
                    nextBeamHitAt = Time.time + BeamHitInterval;
                    player.TakeDamage(DamageInfo.Create(BeamDamage, boss.gameObject, closest));
                    FxKit.Hit(player.Position, new Color(0.65f, 0.90f, 1f), 0.9f);
                    return;
                }
            }
        }

        private void HideBeams()
        {
            for (int i = 0; i < beamBars.Length; i++)
            {
                if (beamBars[i] != null) beamBars[i].gameObject.SetActive(false);
            }
        }

        // ══════════════════ P1 / P3 纵场环形弹幕 + 召唤 ══════════════════

        private void FireToroidalVolley(int count, int summonCount)
        {
            Vector2 origin = boss.Position;
            float offset = Random.Range(0f, 360f);
            float speed = 6.2f;
            float life = EnemyProjectile.LifetimeForRange(15f, speed);

            for (int i = 0; i < count; i++)
            {
                float ang = (offset + 360f * i / count) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                EnemyProjectile.Launch(origin, dir, speed, 15f, life,
                    new Color(0.70f, 0.45f, 1f), null, 0.55f);
            }

            Sfx.Play(Sfx.BossThrow, 0.65f, 0.04f);

            var spawner = EnemySpawner.Instance;
            if (spawner == null || summonCount <= 0) return;

            for (int s = 0; s < summonCount; s++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector2 pt = origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 6.5f;
                if (MapManager.IsWalkable(pt, 0.5f))
                {
                    spawner.SpawnById(SummonId, pt);
                }
            }
        }

        // ══════════════════ P2 双 C 开合与弧墙夹击 ══════════════════

        private void UpdatePhase2VisualAndExposure()
        {
            if (splitRoot != null) splitRoot.transform.position = boss.Position;

            var player = PlayerController.Instance;
            bool insideCoreWindow = player != null && player.IsAlive
                && (player.Position - boss.Position).sqrMagnitude <= P2CoreWindowRadius * P2CoreWindowRadius;

            boss.IncomingDamageScale = insideCoreWindow ? P2CoreDamageScale : P2OuterDamageScale;

            if (coreDisc != null)
            {
                float pulse = 1f + 0.14f * Mathf.Sin(Time.time * 7f);
                ScaleToDiameter(coreDisc, 2.6f * pulse);
                coreDisc.color = insideCoreWindow
                    ? new Color(1f, 0.92f, 0.35f, 0.98f)
                    : new Color(1f, 0.65f, 0.25f, 0.72f);
            }

            if (coreRing != null)
            {
                coreRing.color = insideCoreWindow
                    ? new Color(1f, 0.95f, 0.45f, 0.85f)
                    : new Color(0.85f, 0.65f, 0.30f, 0.35f);
            }
        }

        private IEnumerator TwinCArcClampRoutine()
        {
            if (leftC == null || rightC == null) yield break;

            // 1.5s 夹击预警：双 C 微微外张后红光闪烁
            var arcTop = CreateArcStrip("TwinCArcTop", 1.8f);
            var arcBot = CreateArcStrip("TwinCArcBot", -1.8f);

            float warn = 1.5f;
            while (warn > 0f)
            {
                if (boss == null || !boss.IsAlive || stage != 2 || transitioning)
                {
                    DestroySafe(arcTop);
                    DestroySafe(arcBot);
                    yield break;
                }

                float a = 0.22f + 0.28f * Mathf.Abs(Mathf.Sin(Time.time * 14f));
                SetArcVisual(arcTop, boss.Position + new Vector2(0f, 2.2f), 8.2f, 0.45f, new Color(1f, 0.42f, 0.35f, a));
                SetArcVisual(arcBot, boss.Position + new Vector2(0f, -2.2f), 8.2f, 0.45f, new Color(1f, 0.42f, 0.35f, a));
                warn -= Time.deltaTime;
                yield return null;
            }

            Sfx.Play(Sfx.BossWave, 0.7f, 0.04f);

            // 2.2s 电弧合拢夹击（双 C 从 ±4.5m 合拢到 ±3.1m 再回弹）
            float active = 2.2f;
            float hitCd = 0f;
            while (active > 0f)
            {
                if (boss == null || !boss.IsAlive || stage != 2 || transitioning)
                {
                    DestroySafe(arcTop);
                    DestroySafe(arcBot);
                    yield break;
                }

                float p = 1f - active / 2.2f;
                float xOff = Mathf.Lerp(4.5f, 3.1f, Mathf.Sin(p * Mathf.PI));
                leftC.localPosition = new Vector3(-xOff, 0f, 0f);
                rightC.localPosition = new Vector3(xOff, 0f, 0f);

                float span = xOff * 2f;
                var hot = new Color(0.45f, 0.92f, 1f, 0.85f);
                Vector2 topCenter = boss.Position + new Vector2(0f, 2.2f);
                Vector2 botCenter = boss.Position + new Vector2(0f, -2.2f);
                SetArcVisual(arcTop, topCenter, span, 0.95f, hot);
                SetArcVisual(arcBot, botCenter, span, 0.95f, hot);

                hitCd -= Time.deltaTime;
                var player = PlayerController.Instance;
                if (hitCd <= 0f && player != null && player.IsAlive)
                {
                    Vector2 pp = player.Position;
                    bool hitTop = Mathf.Abs(pp.x - topCenter.x) <= span * 0.5f && Mathf.Abs(pp.y - topCenter.y) <= 0.7f;
                    bool hitBot = Mathf.Abs(pp.x - botCenter.x) <= span * 0.5f && Mathf.Abs(pp.y - botCenter.y) <= 0.7f;
                    if (hitTop || hitBot)
                    {
                        hitCd = 0.35f;
                        player.TakeDamage(DamageInfo.Create(17f, boss.gameObject, pp));
                    }
                }

                active -= Time.deltaTime;
                yield return null;
            }

            if (leftC != null) leftC.localPosition = new Vector3(-4.5f, 0f, 0f);
            if (rightC != null) rightC.localPosition = new Vector3(4.5f, 0f, 0f);
            DestroySafe(arcTop);
            DestroySafe(arcBot);
        }

        private SpriteRenderer CreateArcStrip(string name, float yOffset)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Square;
            sr.sortingOrder = 1192;
            go.transform.position = boss.Position + new Vector2(0f, yOffset);
            TrackHazard(go);
            return sr;
        }

        private static void SetArcVisual(SpriteRenderer sr, Vector2 center, float w, float h, Color c)
        {
            if (sr == null) return;
            sr.transform.position = center;
            ScaleBox(sr, w, h);
            sr.color = c;
        }

        private static void DestroySafe(SpriteRenderer sr)
        {
            if (sr != null && sr.gameObject != null) Destroy(sr.gameObject);
        }

        private void FireCapacitorSalvo()
        {
            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            bool leftSide = Random.value < 0.5f;
            Vector2 origin = new Vector2(leftSide ? -13.2f : 13.2f, 0f);
            FxKit.Ring(origin, 2.8f, new Color(0.40f, 0.85f, 1f), Color.white, 0.6f);

            Vector2 toPlayer = (player.Position - origin).normalized;
            if (toPlayer.sqrMagnitude < 0.001f) toPlayer = leftSide ? Vector2.right : Vector2.left;

            float baseAng = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            float speed = 9.0f;
            float life = EnemyProjectile.LifetimeForRange(24f, speed);

            for (int i = 0; i < 7; i++)
            {
                float ang = (baseAng + Mathf.Lerp(-36f, 36f, i / 6f)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                EnemyProjectile.Launch(origin, dir, speed, 15f, life,
                    new Color(0.38f, 0.88f, 1f), null, 0.50f);
            }

            Sfx.Play(Sfx.BossThrow, 0.65f, 0.04f);
        }

        // ══════════════════ P3 反场箍缩磁极翻转 ══════════════════

        private void UpdatePhase3MagneticField()
        {
            if (Time.time >= nextFlipAt)
            {
                nextFlipAt = Time.time + MagneticFlipInterval;
                inwardPull = !inwardPull;

                if (!inwardPull)
                {
                    // 切换至反场爆破：释放 16 发环形冲击波
                    FireToroidalVolley(16, 0);
                    FxKit.Ring(boss.Position, 7.5f, new Color(1f, 0.45f, 0.25f), Color.white, 0.85f);
                    Sfx.Play(Sfx.BossWave, 0.75f, 0.03f);
                }
                else
                {
                    FxKit.Ring(boss.Position, 7.5f, new Color(0.32f, 0.80f, 1f), Color.white, 0.85f);
                }
            }

            if (fieldRing != null)
            {
                fieldRing.transform.position = boss.Position;
                float wave = Mathf.Repeat(Time.time * 0.9f, 1f);
                float dia = inwardPull ? Mathf.Lerp(12f, 3.2f, wave) : Mathf.Lerp(3.2f, 12f, wave);
                ScaleToDiameter(fieldRing, dia);
                fieldRing.color = inwardPull
                    ? new Color(0.30f, 0.82f, 1f, 0.50f * (1f - wave * 0.6f))
                    : new Color(1f, 0.48f, 0.30f, 0.55f * (1f - wave * 0.6f));
            }

            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            Vector2 toCenter = boss.Position - player.Position;
            float dist = toCenter.magnitude;
            if (dist < 1.2f) return;

            Vector2 dir = (toCenter / dist) * (inwardPull ? 1f : -1f);
            Vector2 delta = dir * (MagneticPullSpeed * Time.deltaTime);
            Vector2 cur = player.Position;
            Vector2 next = cur + delta;

            if (MapManager.IsWalkable(next, player.Radius))
            {
                player.transform.position = new Vector3(next.x, next.y, 0f);
            }
            else if (MapManager.IsWalkable(new Vector2(next.x, cur.y), player.Radius))
            {
                player.transform.position = new Vector3(next.x, cur.y, 0f);
            }
            else if (MapManager.IsWalkable(new Vector2(cur.x, next.y), player.Radius))
            {
                player.transform.position = new Vector3(cur.x, next.y, 0f);
            }
        }

        private void ClearNearbyEnemyBullets()
        {
            EnemyProjectile.SnapshotActive(BulletBuffer);
            for (int i = 0; i < BulletBuffer.Count; i++)
            {
                var b = BulletBuffer[i];
                if (b != null && b.gameObject.activeInHierarchy) b.Recycle();
            }
        }

        private void PushPlayerBack(float minRadius)
        {
            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            Vector2 rel = player.Position - boss.Position;
            float d = rel.magnitude;
            if (d >= minRadius) return;

            Vector2 dir = d > 0.01f ? rel / d : Vector2.down;
            Vector2 target = boss.Position + dir * minRadius;
            if (MapManager.IsWalkable(target, player.Radius))
            {
                player.transform.position = new Vector3(target.x, target.y, 0f);
            }
        }
    }
}
