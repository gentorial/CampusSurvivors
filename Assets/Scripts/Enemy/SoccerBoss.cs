using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 狂野足球 BOSS（提示与特效重做版：全部用程序图形，清晰可读）
    ///
    ///   常态（受伤 ×0.3）
    ///   → 瞄准 2s：脚下一条红色瞄准线跟随玩家
    ///   → 前摇 2s：地面红色预警带从本体向外"填满"，填满即开冲
    ///   → 冲撞 ≤1.2s：沿途每 0.1s 铺一段细长红橙轨迹（3 秒，踩上去掉血）
    ///   → 撞墙眩晕 3s / 进球眩晕 7s（头顶三颗星星绕圈）
    ///   → 进球后固定接「高速回旋」5s（脚下 3 米青蓝风环，免疫子弹、清弹、移速 5）
    ///   → 回到常态
    /// </summary>
    [DefaultExecutionOrder(1400)]
    public sealed class SoccerBoss : BossAttachmentBase
    {
        private const float NormalDamageScale = 0.3f;
        private const float StunnedDamageScale = 1.5f;

        private const float AimSeconds = 2f;
        private const float WindupSeconds = 2f;
        private const float ChargeSpeed = 26f;
        private const float ChargeMaxSeconds = 1.2f;
        private const float SpinSeconds = 5f;
        private const float SpinSpeed = 5f;
        private const float GoalStunSeconds = 7f;
        private const float WallStunSeconds = 3f;
        private const float IdleSeconds = 2f;

        private const float TrailInterval = 0.1f;
        private const float TrailLife = 3f;
        private const float TrailDamage = 6f;

        private enum Phase { Idle, Aiming, Windup, Charging, GoalStun, WallStun, Spin }

        private static readonly List<Projectile> bulletBuffer = new List<Projectile>(64);

        private Phase phase;
        private float phaseTimer;
        private Vector2 aimDir = Vector2.right;
        private float trailTimer;
        private Coroutine unstunRoutine;
        private bool leftGoalAfterStun = true;
        private float goalCooldownUntil;
        private float nextSpinHitTime;

        // 视觉
        private SpriteRenderer line;      // 瞄准线
        private SpriteRenderer warn;      // 前摇预警带
        private GameObject spinRing;      // 回旋风环
        private Transform[] stars;        // 眩晕星星

        private static Sprite white;

        public static void Attach(EnemyAI enemy)
        {
            if (enemy == null || enemy.GetComponent<SoccerBoss>() != null) return;

            // 只有操场 BOSS 才有这套技能：精英怪（体测裁判）绝不能挂上
            var cfg = enemy.Config;

            if (cfg == null || cfg.enemyId != "Enemy_E_BOSS_001") return;

            var fx = enemy.gameObject.AddComponent<SoccerBoss>();
            fx.BindBoss(enemy);
            fx.BuildVisuals();
            fx.EnterIdle();
            Sfx.Play(Sfx.BossSoccer, 0.7f, 0.02f);
        }

        private static Sprite White
        {
            get
            {
                if (white == null) white = SpriteFactory.Square;
                return white;
            }
        }

        // ══════════════ 视觉搭建 ══════════════
        private void BuildVisuals()
        {
            line = MakeBar("AimLine", 1200);
            warn = MakeBar("WarnBand", 1190);

            // 回旋风环（程序圆环）
            spinRing = new GameObject("SpinRing");
            spinRing.transform.SetParent(transform, false);
            spinRing.transform.localPosition = new Vector3(0f, -0.4f, 0f);

            var ringSr = spinRing.AddComponent<SpriteRenderer>();
            ringSr.sprite = SpriteFactory.Ring;
            ringSr.color = new Color(0.45f, 0.9f, 1f, 0.8f);
            ringSr.sortingOrder = 1185;

            float ringSize = 3f;
            float ringSprite = Mathf.Max(0.01f, Mathf.Max(ringSr.sprite.bounds.size.x, ringSr.sprite.bounds.size.y));
            spinRing.transform.localScale = Vector3.one * (ringSize / ringSprite);

            spinRing.SetActive(false);

            // 眩晕星星（三颗小圆点）
            stars = new Transform[3];

            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("StunStar" + i);
                go.transform.SetParent(transform, false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Circle;
                sr.color = new Color(1f, 0.92f, 0.35f, 0.95f);
                sr.sortingOrder = 1210;

                go.transform.localScale = Vector3.one * 0.28f;
                go.SetActive(false);

                stars[i] = go.transform;
            }

            HideAll();
        }

        private SpriteRenderer MakeBar(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = White;
            sr.color = new Color(1f, 0.25f, 0.25f, 0.45f);
            sr.sortingOrder = order;

            go.SetActive(false);

            return sr;
        }

        private void HideAll()
        {
            if (line != null) line.gameObject.SetActive(false);
            if (warn != null) warn.gameObject.SetActive(false);
            if (spinRing != null) spinRing.SetActive(false);

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] != null) stars[i].gameObject.SetActive(false);
            }
        }

        private void SetStars(bool on)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] != null) stars[i].gameObject.SetActive(on);
            }

            if (!on) return;

            // 头顶绕圈
            float t = Time.time * 3.2f;

            for (int i = 0; i < stars.Length; i++)
            {
                float ang = t + i * Mathf.PI * 2f / stars.Length;

                stars[i].localPosition = new Vector3(
                    Mathf.Cos(ang) * 0.85f,
                    1.9f + Mathf.Sin(ang) * 0.25f,
                    0f);
            }
        }

        private void CleanupVisualChildren()
        {
            if (line != null) { Destroy(line.gameObject); line = null; }
            if (warn != null) { Destroy(warn.gameObject); warn = null; }
            if (spinRing != null) { Destroy(spinRing); spinRing = null; }

            if (stars != null)
            {
                for (int i = 0; i < stars.Length; i++)
                {
                    if (stars[i] != null) { Destroy(stars[i].gameObject); stars[i] = null; }
                }
            }
        }

        public override void OnEnemyDespawn()
        {
            StopUnstun();
            CleanupVisualChildren();
            base.OnEnemyDespawn();
        }

        /// <summary>被销毁（回池 / 换图）时把挂在身上的特效全部拆掉，避免箭头残留在别的怪身上。</summary>
        protected override void OnDestroy()
        {
            StopUnstun();
            CleanupVisualChildren();
            base.OnDestroy();
        }

        private void StopUnstun()
        {
            if (unstunRoutine != null)
            {
                StopCoroutine(unstunRoutine);
                unstunRoutine = null;
            }
        }

        private void RestartUnstun(float seconds)
        {
            StopUnstun();
            unstunRoutine = StartCoroutine(Unstun(seconds));
        }

        // ══════════════ 状态机 ══════════════
        private void EnterIdle()
        {
            StopUnstun();
            phase = Phase.Idle;
            phaseTimer = IdleSeconds;

            if (boss != null)
            {
                boss.Stunned = false;
                boss.IncomingDamageScale = NormalDamageScale;
            }

            HideAll();
        }

        private void Update()
        {
            if (boss == null || !boss.IsAlive)
            {
                HideAll();
                return;
            }

            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            float now = Time.time;
            if (boss.Status.IsFrozen(now)) return;

            // 每帧都检查：BOSS 只要压到球门格子里就算进球（离开球门并过冷却后才允许再次触发）
            TickGoalProximity();

            phaseTimer -= Time.deltaTime;

            switch (phase)
            {
                case Phase.Idle:
                    if (phaseTimer <= 0f && !boss.Status.IsSilenced(now)) EnterAim();
                    break;

                case Phase.Aiming:
                    TickAim();
                    if (phaseTimer <= 0f) EnterWindup();
                    break;

                case Phase.Windup:
                    TickWindup();
                    if (phaseTimer <= 0f) EnterCharge();
                    break;

                case Phase.Charging:
                    TickCharge();
                    break;

                case Phase.Spin:
                    TickSpin();
                    break;

                case Phase.GoalStun:
                case Phase.WallStun:
                    SetStars(true);

                    if (phaseTimer <= 0f)
                    {
                        if (phase == Phase.GoalStun) EnterSpin();
                        else EnterIdle();
                    }
                    break;
            }
        }

        // ── 瞄准：红色细线跟随玩家 ──
        private void EnterAim()
        {
            phase = Phase.Aiming;
            phaseTimer = AimSeconds;

            line.gameObject.SetActive(true);
            warn.gameObject.SetActive(false);
        }

        private void TickAim()
        {
            TrackPlayer();

            float len = ChargeSpeed * ChargeMaxSeconds * 0.75f;

            PlaceBar(line, boss.Position + aimDir * (len * 0.5f), aimDir, len, 0.14f,
                new Color(1f, 0.3f, 0.3f, 0.5f + Mathf.Sin(Time.time * 12f) * 0.2f));
        }

        // ── 前摇：预警带"填满" ──
        private void EnterWindup()
        {
            phase = Phase.Windup;
            phaseTimer = WindupSeconds;

            line.gameObject.SetActive(false);
            warn.gameObject.SetActive(true);

            // 前摇：站定不动（方向已锁定）
            boss.Stunned = true;
        }

        private void TickWindup()
        {
            float len = ChargeSpeed * ChargeMaxSeconds;
            float progress = 1f - Mathf.Clamp01(phaseTimer / WindupSeconds);
            float cur = Mathf.Max(0.2f, len * progress);

            PlaceBar(warn, boss.Position + aimDir * (cur * 0.5f), aimDir, cur, 1.6f,
                new Color(1f, 0.15f, 0.12f, 0.22f + progress * 0.4f));
        }

        // ── 冲撞 ──
        private void EnterCharge()
        {
            phase = Phase.Charging;
            phaseTimer = ChargeMaxSeconds;

            warn.gameObject.SetActive(false);
            trailTimer = 0f;

            boss.Stunned = false;

            Sfx.Play(Sfx.BossCharge, 0.65f);
        }

        /// <summary>贴着球门走过去也会判进球，避免"冲过头没触发"；离开球门并过冷却后才允许下一次判定。</summary>
        private void TickGoalProximity()
        {
            if (boss == null || !boss.IsAlive) return;

            bool inGoal = HitGoal(boss.Position);

            if (!leftGoalAfterStun)
            {
                if (!inGoal) leftGoalAfterStun = true;
                return;
            }

            if (phase == Phase.GoalStun || phase == Phase.Spin) return;
            if (Time.time < goalCooldownUntil) return;
            if (!inGoal) return;

            Burst(boss.Position);
            EnterGoalStun();
        }

        private void TickCharge()
        {
            Vector2 next = boss.Position + aimDir * ChargeSpeed * Time.deltaTime;

            // 先判进球：球门本身可能被标记成不可通行，必须先于撞墙判定
            if (leftGoalAfterStun && Time.time >= goalCooldownUntil && HitGoal(next))
            {
                boss.transform.position = new Vector3(next.x, next.y, 0f);

                Burst(next);
                EnterGoalStun();
                return;
            }

            if (!MapManager.IsWalkable(next, 0.8f))
            {
                Burst(boss.Position);
                EnterWallStun();
                return;
            }

            boss.transform.position = new Vector3(next.x, next.y, 0f);

            var player = PlayerController.Instance;

            if (player != null && player.IsAlive && (player.Position - next).sqrMagnitude < 1.5f * 1.5f)
            {
                player.TakeDamage(DamageInfo.Create(28f, boss.gameObject, next));
                Burst(next);
                EnterWallStun();
                return;
            }

            trailTimer -= Time.deltaTime;

            if (trailTimer <= 0f)
            {
                trailTimer = TrailInterval;
                DropTrail(next);
            }

            if (phaseTimer <= 0f) EnterIdle();
        }

        private void EnterWallStun()
        {
            phase = Phase.WallStun;
            phaseTimer = WallStunSeconds;

            HideAll();

            boss.Stunned = true;
            boss.IncomingDamageScale = 1f;

            SetStars(true);

            MapManager.Instance?.ShowToast("撞墙！狂野足球自己晕了", 2.5f);

            RestartUnstun(WallStunSeconds);
        }

        private void EnterGoalStun()
        {
            phase = Phase.GoalStun;
            phaseTimer = GoalStunSeconds;
            leftGoalAfterStun = false;

            HideAll();

            boss.Stunned = true;
            boss.IncomingDamageScale = StunnedDamageScale;

            SetStars(true);
            MapManager.Instance?.ShowToast("进球！狂野足球晕头转向", 3.5f, 44f);

            Sfx.Play(Sfx.BossSummon, 0.8f, 0.02f);

            // 大范围庆祝环 + 金色火花
            FxKit.Ring(boss.Position, 4.2f, new Color(1f, 0.85f, 0.35f), Color.white, 0.7f);
            FxKit.Sparks(boss.Position, 26, 6.5f, new Color(1f, 0.9f, 0.4f), new Color(1f, 0.55f, 0.2f), 0.2f, 0.8f);

            // 屏幕闪一下，明确"进球"这个事件
            if (ScreenFlash.Instance != null) ScreenFlash.Instance.Flash(new Color(1f, 0.9f, 0.5f, 0.35f), 0.25f);

            RestartUnstun(GoalStunSeconds);
        }

        private IEnumerator Unstun(float seconds)
        {
            yield return new WaitForSeconds(seconds);

            unstunRoutine = null;

            if (boss != null && boss.IsAlive && (phase == Phase.GoalStun || phase == Phase.WallStun))
            {
                boss.Stunned = false;
            }
        }

        // ── 高速回旋 ──
        private void EnterSpin()
        {
            StopUnstun();
            phase = Phase.Spin;
            phaseTimer = SpinSeconds;
            goalCooldownUntil = Time.time + 1.5f;
            nextSpinHitTime = 0f;

            SetStars(false);

            boss.Stunned = false;
            boss.IncomingDamageScale = NormalDamageScale;

            float baseSpeed = boss.Config != null ? boss.Config.SafeMoveSpeed : 1f;
            boss.BuffSpeed(SpinSpeed / Mathf.Max(0.1f, baseSpeed), SpinSeconds, 0f);

            spinRing.SetActive(true);
            trailTimer = 0f;

            MapManager.Instance?.ShowToast("高速回旋！", 2f);
        }

        private void TickSpin()
        {
            if (spinRing != null)
            {
                spinRing.transform.Rotate(0f, 0f, 420f * Time.deltaTime);

                var sr = spinRing.GetComponent<SpriteRenderer>();

                if (sr != null)
                {
                    var c = sr.color;
                    c.a = 0.55f + Mathf.Sin(Time.time * 5f) * 0.2f;
                    sr.color = c;
                }
            }

            bool inGoal = HitGoal(boss.Position);
            if (!leftGoalAfterStun)
            {
                if (!inGoal) leftGoalAfterStun = true;
            }
            else if (Time.time >= goalCooldownUntil && inGoal)
            {
                Burst(boss.Position);
                EnterGoalStun();
                return;
            }

            DestroyPlayerBullets(boss.Position, 2.4f);

            var player = PlayerController.Instance;

            if (player != null && player.IsAlive && Time.time >= nextSpinHitTime
                && (player.Position - boss.Position).sqrMagnitude < 2.0f * 2.0f)
            {
                nextSpinHitTime = Time.time + 0.5f;
                player.TakeDamage(DamageInfo.Create(24f, boss.gameObject, boss.Position));
            }

            trailTimer -= Time.deltaTime;

            if (trailTimer <= 0f)
            {
                trailTimer = 0.45f;
                DropTrail(boss.Position);
            }

            if (phaseTimer <= 0f)
            {
                spinRing.SetActive(false);
                EnterIdle();
            }
        }

        private static void DestroyPlayerBullets(Vector2 center, float radius)
        {
            Projectile.SnapshotActive(bulletBuffer);

            float maxSqr = radius * radius;

            for (int i = 0; i < bulletBuffer.Count; i++)
            {
                var b = bulletBuffer[i];

                if (b == null || !b.gameObject.activeInHierarchy) continue;

                if (((Vector2)b.transform.position - center).sqrMagnitude <= maxSqr) b.Recycle();
            }
        }

        // ══════════════ 工具 ══════════════
        private void TrackPlayer()
        {
            var player = PlayerController.Instance;

            if (player == null) return;

            Vector2 d = player.Position - boss.Position;

            if (d.sqrMagnitude > 0.01f) aimDir = d.normalized;
        }

        /// <summary>把一根 1×1 的白方块摆成"长 len、宽 width"的条，并朝向 dir。</summary>
        private void PlaceBar(SpriteRenderer sr, Vector2 center, Vector2 dir, float len, float width, Color color)
        {
            if (sr == null) return;

            sr.transform.position = new Vector3(center.x, center.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            sr.transform.localScale = new Vector3(len, width, 1f);
            sr.color = color;
        }

        /// <summary>冲撞 / 回旋沿路留下的细长火痕（3 秒，踩上去持续掉血）。</summary>
        private void DropTrail(Vector2 at)
        {
            var go = new GameObject("FireTrail");
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = White;
            sr.color = new Color(1f, 0.45f, 0.2f, 0.75f);
            sr.sortingOrder = 700;

            float ang = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            go.transform.localScale = new Vector3(1.3f, 0.55f, 1f);

            var zone = go.AddComponent<OilZone>();
            zone.Setup(0.75f, TrailLife, TrailDamage, 0.5f);

            TrackHazard(go);
        }

        /// <summary>撞击/进球的小冲击：一圈快速扩散的白色细环。</summary>
        private void Burst(Vector2 at)
        {
            var go = new GameObject("Burst");
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Ring;
            sr.color = new Color(1f, 0.75f, 0.3f, 0.9f);
            sr.sortingOrder = 1215;

            go.transform.localScale = Vector3.one * 0.6f;

            var fx = go.AddComponent<SoccerBurstRing>();
            fx.Setup(3.2f, 0.4f);

            TrackHazard(go);
        }

        private bool HitGoal(Vector2 p)
        {
            var mgr = MapManager.Instance;

            if (mgr == null || mgr.CurrentMap == null) return false;

            var goals = mgr.CurrentMap.goalZones;

            if (goals == null) return false;

            for (int i = 0; i < goals.Length; i++)
            {
                if (goals[i] == null) continue;

                // 球门本身不大，BOSS 体积又大 —— 用矩形真正中心 + 外扩半个身位判定
                var r0 = goals[i];
                var center = r0.Center;

                float dx = Mathf.Abs(p.x - center.x);
                float dy = Mathf.Abs(p.y - center.y);

                if (dx <= r0.w * 0.5f + 0.8f && dy <= r0.h * 0.5f + 0.8f)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>冲击环：从 from 扩到 to，淡出后自毁。</summary>
    public sealed class SoccerBurstRing : MonoBehaviour
    {
        private float target;
        private float life;
        private float age;

        public void Setup(float endScale, float lifetime)
        {
            target = endScale;
            life = Mathf.Max(0.05f, lifetime);
        }

        private void Update()
        {
            age += Time.deltaTime;

            float t = Mathf.Clamp01(age / life);

            transform.localScale = Vector3.one * Mathf.Lerp(0.6f, target, t);

            var sr = GetComponent<SpriteRenderer>();

            if (sr != null)
            {
                var c = sr.color;
                c.a = 0.9f * (1f - t);
                sr.color = c;
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }
}
