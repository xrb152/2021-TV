using Spine.Unity;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RangeActor : MonoBehaviour
{
    [Header("Manager Controller")]
    private SkeletonAnimation animationController;

    [Header("Objects Controller")]
    public GameObject bulletPrefab;

    [Header("Position Manager")]
    public Transform firePoint;

    [Header("float Manager")]
    internal float bulletSpeed = 20f;
    internal float shootingDelay = 1.5f;
    internal float CurrentHealth = 100f;

    [Header("Animation Name")]
    /// <summary>开火动画，按骨骼里真实存在的名字解析，见 EnsureAnimations</summary>
    private string attackAnim = "attack_range_6_7";
    private string idleAnim = "idle";
    private bool animResolved = false;
    private bool idleStarted = false;
    private string currentAnim = "";

    [Header("Boolean Manager")]
    private bool isShooting = false;
    private bool warnedNoBullet = false;

    /// <summary>当前朝向：1 = 原始方向，-1 = 水平镜像</summary>
    private float facing = 1f;
    [Tooltip("美术默认朝向：勾上 = 贴图本身朝右（武器在身体右侧）。" +
             "如果发现单位总是背对目标，把这个勾反选一次即可。")]
    [SerializeField] private bool artFacesRight = true;

    private void Awake()
    {
        animationController = GetComponentInChildren<SkeletonAnimation>();
        EnsureAnimations();
        PlaySafe(idleAnim, true);
        if (animResolved) idleStarted = true;
    }
    private void Update()
    {
        if(CurrentHealth <= 0) { Destroy(this.gameObject); return; }

        // Awake 时骨架可能还没建好（SkeletonAnimation 在自己 Awake 里 Initialize），
        // 那时播不了 idle，单位会一直僵在默认姿势 —— 每帧补一次，成功后就不再来。
        if (!idleStarted)
        {
            EnsureAnimations();
            if (animResolved)
            {
                PlaySafe(idleAnim, true);
                idleStarted = true;
            }
        }

        if (isShooting) return;
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enermy");
        LevelManager manager = FindAnyObjectByType<LevelManager>();
        if (enemies.Length > 0 && manager != null && manager.EnemyEnterd == true)
        {
            Shoot();
        }
    }

    // ---------------- 动画名解析 ----------------

    /// <summary>
    /// 每套骨骼的动画名并不统一：
    ///   character_mini_range → idle / attack_range_1_2 / attack_range_3_4 / attack_range_5 / attack_range_6_7 ...
    ///   rocket（r6 那只"坦克"）→ 只有 idle / attack / die
    /// 原来代码把 "attack_range_6_7" 写死，遇到 rocket 骨骼时
    /// Spine 的 AnimationState.SetAnimation(int,string,bool) 会直接
    /// throw ArgumentException("Animation not found")，协程当场中断，
    /// isShooting 永远停在 true —— 这只单位从此再也不开火。
    /// 所以这里按优先级挑一个骨骼里真实存在的名字，找不到就用空（不播放）。
    /// </summary>
    private void EnsureAnimations()
    {
        if (animResolved) return;
        if (animationController == null) animationController = GetComponentInChildren<SkeletonAnimation>();
        if (animationController == null) { animResolved = true; return; }

        // SkeletonAnimation 的骨架在它自己的 Awake/Initialize 里才建好，
        // 组件 Awake 顺序不保证，所以拿不到就下一帧再试，不要锁死默认值。
        Spine.Skeleton skeleton = animationController.Skeleton;
        if (skeleton == null || skeleton.Data == null) return;
        Spine.SkeletonData data = skeleton.Data;

        attackAnim = FirstExisting(data,
            "attack_range_6_7", "attack_range_5", "attack_range_3_4", "attack_range_1_2",
            "iron_attack", "ninja_range_attack_1_2_3", "attack", "run");
        idleAnim = FirstExisting(data, "idle", "iron_idle", "ninja_range_idle", "idle");
        animResolved = true;
    }

    private static string FirstExisting(Spine.SkeletonData data, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (!string.IsNullOrEmpty(names[i]) && data.FindAnimation(names[i]) != null) return names[i];
        }
        return null;
    }

    /// <summary>安全播放：动画不存在时只告警，绝不抛异常打断调用方协程</summary>
    private void PlaySafe(string animName, bool loop)
    {
        if (animationController == null || string.IsNullOrEmpty(animName)) return;
        if (currentAnim == animName) return;
        try
        {
            animationController.AnimationState.SetAnimation(0, animName, loop);
            currentAnim = animName;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[远程] {name} 播放动画 {animName} 失败：{e.Message}");
        }
    }

    // ---------------- 开火 ----------------

    private void Shoot()
    {
        EnsureAnimations();
        GameObject closestEnemy = FindClosestEnemy();
        if (closestEnemy != null && FindAnyObjectByType<LevelManager>().EnemyEnterd == true)
        {
            FaceTowards(closestEnemy.transform.position);
            // Start the shooting delay coroutine
            StartCoroutine(ShootingDelay(closestEnemy));
        }
    }
    private GameObject FindClosestEnemy()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enermy");

        GameObject closestEnemy = null;
        float closestDistance = Mathf.Infinity;
        Vector2 characterPosition = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null) continue;
            Vector2 enemyPosition = enemy.transform.position;
            float distance = Vector2.Distance(characterPosition, enemyPosition);

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestEnemy = enemy;
            }
        }

        return closestEnemy;
    }

    /// <summary>
    /// 转身：只翻 Spine 视觉节点，不动根节点。
    /// 远程单位原来完全不会转身，合成出来的兵经常背对最近的那只敌人开火。
    /// </summary>
    private void FaceTowards(Vector3 worldPos)
    {
        if (animationController == null) return;
        float dx = worldPos.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.05f) return;

        // 贴图和近战同一套美术，默认朝右（武器在身体右侧）：
        // 目标在右边保持原样，目标在左边才镜像。
        float want = artFacesRight
            ? (dx > 0f ? 1f : -1f)
            : (dx > 0f ? -1f : 1f);

        // 和近战一样，用「当前真实缩放符号」判定，而不是只信缓存的 facing ——
        // 合成出来的单位身上可能带着上一套外观留下的镜像状态。
        Transform visual = animationController.transform;
        Vector3 s = visual.localScale;
        float cur = Mathf.Sign(s.x == 0f ? 1f : s.x);
        facing = want;
        if (Mathf.Approximately(want, cur)) return;

        visual.localScale = new Vector3(want * Mathf.Abs(s.x == 0f ? 1f : s.x), s.y, s.z);
    }

    private IEnumerator ShootingDelay(GameObject closestEnemy)
    {
        isShooting = true;
        PlaySafe(attackAnim, true);

        // firePoint 下面挂的是枪口粒子；没有子节点就直接跳过，
        // 否则 GetChild(0) 会抛 IndexOutOfRange 把协程打死。
        if (firePoint != null && firePoint.childCount > 0)
        {
            ParticleSystem muzzle = firePoint.GetChild(0).GetComponent<ParticleSystem>();
            if (muzzle != null) muzzle.Play();
        }
        AudioSource audio = GetComponent<AudioSource>();
        if (audio != null) audio.Play();

        // Wait for the shooting delay
        yield return new WaitForSeconds(0.02f);

        FireBullet(closestEnemy);

        yield return new WaitForSeconds(shootingDelay);

        // Reset shooting flag and play idle animation
        isShooting = false;
        PlaySafe(idleAnim, true);
    }

    /// <summary>
    /// 生成子弹。整段用 try 包住：一旦这里抛异常，协程会在
    /// isShooting 还是 true 的时候结束，这只单位就永久停火了。
    /// </summary>
    private void FireBullet(GameObject closestEnemy)
    {
        if (closestEnemy == null) return;
        if (bulletPrefab == null)
        {
            if (!warnedNoBullet)
            {
                warnedNoBullet = true;
                Debug.LogWarning($"[远程] {name} 的 bulletPrefab 是空的，无法开火");
            }
            return;
        }

        // 没有枪口就退化成从身体中心发射：宁可子弹位置差一点，也不要站着不打
        Vector3 muzzle = firePoint != null ? firePoint.position : transform.position;

        try
        {
            Vector2 direction = closestEnemy.transform.position - muzzle;
            direction.Normalize();
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            // Instantiate a bullet at the fire point position with the calculated rotation
            GameObject bullet = Instantiate(bulletPrefab, muzzle, Quaternion.AngleAxis(angle, Vector3.forward));

            PoolBullet pool = FindAnyObjectByType<PoolBullet>();
            if (pool != null) bullet.transform.SetParent(pool.transform);

            // 合成守卫：子弹带上本单位的实际伤害，供 Enemy 命中时读取
            MergeUnit merge = GetComponent<MergeUnit>();
            float mul = merge != null ? merge.DamageMul : 1f;
            BulletDamage bd = bullet.GetComponent<BulletDamage>();
            if (bd == null) bd = bullet.AddComponent<BulletDamage>();
            bd.Damage = 5f * mul;

            // Set the bullet's velocity to move in the calculated direction
            Rigidbody2D bulletRigidbody = bullet.GetComponent<Rigidbody2D>();
            if (bulletRigidbody != null) bulletRigidbody.velocity = direction * bulletSpeed;

            // Destroy the bullet after a specified duration
            Destroy(bullet, 4);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[远程] {name} 发射子弹失败：{e.Message}");
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Enermy"))
        {
            StartCoroutine(LoadingDestroy());
        }
    }
    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Enermy"))
        {
            StopCoroutine(LoadingDestroy());
        }
    }
    IEnumerator LoadingDestroy()
    {
        yield return new WaitForSeconds(0.3f);
        CurrentHealth -= 20;
        StartCoroutine(LoadingDestroy());
    }
}
