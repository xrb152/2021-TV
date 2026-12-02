using Pathfinding;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine;
using TMPro;
using Spine.Unity;
using Spine;

public class MeeleActor : MonoBehaviour
{
    [SerializeField] private Transform spriteTransform; // Reference to the object's sprite transform
    [Tooltip("转向死区：目标横向偏差小于这个值时保持当前朝向，避免沿竖直路线走时来回抖")]
    [SerializeField] private float flipThreshold = 0.15f;
    [Tooltip("美术默认朝向：勾上 = 贴图本身朝右（武器在身体右侧，按钮图标就是这个朝向）。" +
             "如果发现单位总是背对目标，把这个勾反选一次即可。")]
    [SerializeField] private bool artFacesRight = true;

    [Header("Controller Manager")]
    private AIDestinationSetter destinationSetter;
    private CharManager managerPosition;
    private AIPath pathFinding;
    private SkeletonAnimation animations;

    [Header("Target Controller")]
    private GameObject[] listActiveEnemy;

    [Header("Internal Integer")]
    internal int currentTarget = 0;

    [Header("Boolean Manager")]
    internal bool itsIdle = true;
    internal bool itsAttack = true;
    internal bool itsRun = true;
    internal bool followRandomly = false;

    private GameObject followingObject;
    private GameObject hittingObject;

    /// <summary>当前朝向：1 = 原始方向，-1 = 水平镜像</summary>
    private float facing = 1f;
    /// <summary>是否已经把自己计入目标敌人的 CurrentAttack 配额（配额上限 3）</summary>
    private bool registered = false;
    /// <summary>当前正在播放的动画名，避免每帧重复 SetAnimation</summary>
    private string currentAnim = "";
    /// <summary>当前播放的是不是攻击动作（攻击期间不要被待机兜底抢走）</summary>
    private bool inAttackAnim = false;

    private void Awake()
    {
        destinationSetter = GetComponent<AIDestinationSetter>();
        managerPosition = FindAnyObjectByType<CharManager>();
        animations = GetComponentInChildren<SkeletonAnimation>();
        pathFinding = GetComponent<AIPath>();
        spriteTransform = GetComponent<Transform>();
    }

    private void Start()
    {
        if (pathFinding != null && managerPosition != null)
        {
            pathFinding.endReachedDistance = managerPosition.StopDistance;
        }
        RefreshEnemyList();
    }

    private void Update()
    {
        if (listActiveEnemy == null) RefreshEnemyList();

        if (listActiveEnemy.Length > 0)
        {
            LevelManager Manager = FindAnyObjectByType<LevelManager>();
            if (followingObject == null)
            {
                currentTarget = Random.Range(0, listActiveEnemy.Length);
                followingObject = listActiveEnemy[currentTarget];
                followRandomly = false; // Added to prevent random following immediately
            }
            else if (followingObject != null && followRandomly == false)
            {
                // 朝向每帧都跟着目标走。原来是 LeftChecker/RightChecker 各锁一次，
                // 翻过两次以后就永远不再翻 —— 长命的合成单位就会歪着头站在场上。
                FaceTowards(followingObject.transform.position);

                if (followingObject != null && followingObject.GetComponent<Enemy>() != null && followingObject.GetComponent<Enemy>().CurrentAttack < 3)
                {
                    if (Manager != null && Manager.EnemyEnterd)
                    {
                        PlayAnim("run", true);
                        if (!registered)
                        {
                            registered = true;
                            followingObject.GetComponent<Enemy>().CurrentAttack += 1;
                        }

                        destinationSetter.target = followingObject.transform;
                        destinationSetter.enabled = true;

                        itsIdle = true;
                        itsRun = false;
                    }
                }
                else
                {
                    // 目标被别人抢满 / 已经死了：把配额还回去再放手，
                    // 否则 CurrentAttack 只涨不跌，场上敌人很快全部"饱和"。
                    ReleaseTarget();
                }

                bool allObjectsMeetCondition = true;
                foreach (GameObject obj in listActiveEnemy)
                {
                    if (obj == null || obj.GetComponent<Enemy>() == null || obj.GetComponent<Enemy>().CurrentAttack < 3)
                    {
                        allObjectsMeetCondition = false;
                        break;
                    }
                }

                if (allObjectsMeetCondition)
                {
                    // All objects meet the condition
                    followRandomly = true;
                }
                else if (followingObject != null && followingObject.GetComponent<Enemy>() != null && followingObject.GetComponent<Enemy>().CurrentAttack > 3)
                {
                    // At least one object does not meet the condition
                    ReleaseTarget();
                    followRandomly = false;
                }
            }
            else if (followRandomly == true)
            {
                if (followingObject != null)
                {
                    FaceTowards(followingObject.transform.position);
                    destinationSetter.target = followingObject.transform;
                    destinationSetter.enabled = true;
                }
            }

            // 朝向：跑、打、等都要对着目标。贴脸打的时候以身边的敌人为准，
            // 否则会一边挥刀一边朝着远处的目标转身。
            GameObject faceTarget = hittingObject != null ? hittingObject : followingObject;
            if (faceTarget != null) FaceTowards(faceTarget.transform.position);

            // 有敌人但一个都追不了（配额满了 / 目标刚死）时，至少播 idle，
            // 不要停在上一次的攻击姿势上，看起来就像单位卡死了。
            if (!inAttackAnim && !Chasing()) PlayIdle();
        }
        else if (itsIdle)
        {
            PlayIdle();
            itsAttack = true;
            itsRun = true;
            itsIdle = false;
        }

        RefreshEnemyList(); // Moved outside the else if (itsIdle == false) block
    }

    private void RefreshEnemyList()
    {
        listActiveEnemy = GameObject.FindGameObjectsWithTag("Enermy");
        if (listActiveEnemy == null) listActiveEnemy = new GameObject[0];
    }

    /// <summary>是不是真的在往目标走（有目标且寻路开启）</summary>
    private bool Chasing()
    {
        return followingObject != null && destinationSetter != null && destinationSetter.enabled;
    }

    /// <summary>
    /// 释放当前目标：把计入 Enemy.CurrentAttack 的配额还回去。
    /// 合成守卫每次升级都会 Destroy 旧单位，原来只在 OnDestroy 里按
    /// followingObject 是否为 null 决定还不还，配额只涨不跌，
    /// 几轮之后场上敌人全部 CurrentAttack >= 3，近战兵就集体不追人了。
    /// </summary>
    private void ReleaseTarget()
    {
        if (followingObject != null)
        {
            Enemy enemy = followingObject.GetComponent<Enemy>();
            if (registered && enemy != null && enemy.CurrentAttack > 0) enemy.CurrentAttack -= 1;
        }
        registered = false;
        followingObject = null;
        if (destinationSetter != null) destinationSetter.enabled = false;
    }

    private void FaceTowards(Vector3 worldPos)
    {
        if (spriteTransform == null) return;
        float dx = worldPos.x - transform.position.x;
        if (Mathf.Abs(dx) < flipThreshold) return;

        // 贴图本身是「朝右」的：底部单位按钮图标里，这把枪就握在身体右侧。
        // 所以目标在右边 → 保持原样；目标在左边 → 才水平镜像。
        // （原版代码是反的：direction.x > 0 就镜像，等于朝左走时反而面向右，
        //   只是以前单位基本沿竖直路走、横向几乎不动，而且 LeftChecker/RightChecker
        //   各只能翻一次，所以这个反向一直没暴露出来。）
        float want = artFacesRight
            ? (dx > 0f ? 1f : -1f)
            : (dx > 0f ? -1f : 1f);

        // 判断"要不要翻"要看当前实际的缩放符号，不能只看缓存的 facing。
        // 合成升级时 LevelManager 会把旧单位的 localScale.x 符号继承给新生成的单位，
        // 而新挂上的 MeeleActor 里 facing 初值是 +1 —— 一旦继承来的是 -1，
        // 缓存值和真实朝向就错开了，之后只在"反过来"的时候才翻，
        // 表现就是这只兵一直背对目标跑。
        Vector3 s = spriteTransform.localScale;
        float cur = Mathf.Sign(s.x == 0f ? 1f : s.x);
        facing = want;
        if (Mathf.Approximately(want, cur)) return;

        spriteTransform.localScale = new Vector3(want * Mathf.Abs(s.x == 0f ? 1f : s.x), s.y, s.z);
    }

    /// <summary>按名字播放动画：名字不存在就跳过，绝不抛异常；同一个动画不重复设置</summary>
    private void PlayAnim(string animName, bool loop)
    {
        if (animations == null || string.IsNullOrEmpty(animName)) return;
        if (currentAnim == animName) return;
        try
        {
            if (animations.Skeleton != null && animations.Skeleton.Data != null &&
                animations.Skeleton.Data.FindAnimation(animName) == null) return;
            animations.AnimationState.SetAnimation(0, animName, loop);
            currentAnim = animName;
            // attack_melee_1_4 / attack_melee_2_3_5_6 是同一套攻击动作按皮肤分段，
            // 记一下"现在在攻击"，免得待机兜底把攻击姿势抢掉。
            inAttackAnim = animName.Contains("attack");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[近战] {name} 播放动画 {animName} 失败：{e.Message}");
        }
    }

    private void PlayIdle()
    {
        PlayAnim("idle", true);
    }

    private void OnDestroy()
    {
        if (registered && followingObject != null && followingObject.GetComponent<Enemy>() != null && followingObject.GetComponent<Enemy>().CurrentAttack > 0)
        {
            followingObject.GetComponent<Enemy>().CurrentAttack -= 1;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Enermy"))
        {
            AudioSource audio = GetComponent<AudioSource>();
            if (audio != null) audio.Play();
            if (itsAttack)
            {
                hittingObject = collision.gameObject;
                // 贴上来就打的话，立刻转身对着它，别挥刀挥到反方向
                FaceTowards(collision.transform.position);
                StartHit(hittingObject);
                PlayAnim("attack_melee_1_4", true);
                itsRun = true;
                itsIdle = true;
                itsAttack = false;
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Enermy"))
        {
            itsAttack = true;
            AudioSource audio = GetComponent<AudioSource>();
            if (audio != null) audio.Play();
            StopHit();

            // 原来这里放的是 attack_melee_2_3_5_6 —— 那只是同一套攻击动作的另一个皮肤段，
            // 于是敌人走了之后单位会一直保持着"挥刀"的姿势站在原地。改成回到待机，
            // 下一帧如果还有目标，Update 会自己切回 run。
            inAttackAnim = false;
            PlayIdle();
            hittingObject = null;
            itsRun = true;
            itsIdle = true;
            itsAttack = false;
        }
    }

    private Coroutine hitRoutine;

    private void StartHit(GameObject obj)
    {
        StopHit();
        hitRoutine = StartCoroutine(HittingObjects(obj));
    }

    private void StopHit()
    {
        if (hitRoutine != null)
        {
            StopCoroutine(hitRoutine);
            hitRoutine = null;
        }
    }

    /// <summary>
    /// 每 0.5~1 秒打一次贴身的敌人。
    /// 原版在结尾又 StartCoroutine(HittingObjects(...)) 递归调用自己，
    /// 而 OnTriggerExit 里的 StopCoroutine(HittingObjects(...)) 传的是一个新建的枚举器，
    /// 根本停不掉已经在跑的那条 —— 结果一旦碰过一次敌人，这个协程就会无限自我复制下去，
    /// 敌人走了还在打空，合成拆掉单位时更是留一堆野协程。改成单条循环 + 句柄停止。
    /// </summary>
    IEnumerator HittingObjects(GameObject obj)
    {
        while (obj != null)
        {
            yield return new WaitForSeconds(Random.Range(0.5f, 1));
            if (obj == null) break;
            Enemy enemy = obj.GetComponent<Enemy>();
            if (enemy == null) break;

            // 合成守卫：伤害随等级成长
            MergeUnit merge = GetComponent<MergeUnit>();
            float mul = merge != null ? merge.DamageMul : 1f;
            enemy.HealthValue -= 25f * mul;
        }
        hitRoutine = null;
    }
}
