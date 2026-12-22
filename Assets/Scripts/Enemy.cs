using Pathfinding;
using Spine.Unity;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    [Header("Controller Manager")]
    private AIDestinationSetter destinationSetter;
    private CharManager managerPosition;
    private AIPath pathFinding;
    private SkeletonAnimation animationController;

    [Header("GameObjects")]
    public GameObject EffectEnergy;

    [Header("Boolean Manager")]
    internal bool moveHome = true;
    internal bool idle = true;
    internal bool walk = true;
    internal bool dead = true;
    internal bool attack = true;
    internal bool foundClosestObject = false; // Add a flag to track if the closest object is found
    private bool defeated = false;  // 死亡结算只做一次

    // 沙暴循环：血条用固定暖红，受击才出现，不再有颜色匹配
    private Transform visualAnchor;        // 世界朝向的容器，抵消预制体根节点的 -90°X
    private SpriteRenderer hpBarBg;        // 血条底
    private SpriteRenderer hpBarFill;      // 血条填充
    private float maxHealth = 70f;
    private float hpBarHideAt;             // 血条自动收起的时间点
    private float baseSpeed = 5f;          // AIPath 原始移速，沙暴时按倍率放大

    [Header("Strings manager")]
    internal string[] tagsToSearch = {"Barel" ,"Player" };

    [Header("Floating manager")]
    internal float minDistance = 3f;
    internal float HealthValue = 70f;

    [Header("Integer Controller")]
    internal int CurrentAttack = 0;

    private void Awake()
    {
        destinationSetter = GetComponent<AIDestinationSetter>();
        managerPosition = FindAnyObjectByType<CharManager>();
        animationController = GetComponentInChildren<SkeletonAnimation>();
        pathFinding = GetComponent<AIPath>();
        if (pathFinding != null)
        {
            baseSpeed = pathFinding.maxSpeed;
            if (baseSpeed <= 0f) baseSpeed = 5f;
        }
    }

    private void Start()
    {
        animationController.AnimationState.SetAnimation(0, "walk", true);
        pathFinding.endReachedDistance = managerPosition.StopDistance;
        PositionFollow = managerPosition.ListPosition[Random.Range(0, managerPosition.ListPosition.Length)].gameObject;
        EnsureVisuals();
    }

    /// <summary>建好头顶血条（受击时出现）；已经建过就不重复挂。</summary>
    private void EnsureVisuals()
    {
        if (hpBarFill != null) return;

        maxHealth = Mathf.Max(1f, HealthValue);

        // 跟骨骼用同一个排序层，血条抬到头顶
        int baseOrder = 0;
        int layerId = 0;
        // 用 Renderer 而不是 MeshRenderer，Spine 换了渲染方式也能取到
        Renderer skeletonRenderer = animationController != null ? animationController.GetComponent<Renderer>() : null;
        if (skeletonRenderer != null)
        {
            baseOrder = skeletonRenderer.sortingOrder;
            layerId = skeletonRenderer.sortingLayerID;
        }

        // 敌人预制体根节点带 -90°X 旋转（Spine 需要），直接挂 Sprite 会被一起转平：
        // 从正面相机看只剩一条线（等于隐形），血条的 y 也会被映射到深度方向而跑偏。
        // 所以先建一个「世界朝向」的容器，视觉件都挂它下面，Sprite 才能正面朝镜头、y 才是真正的向上。
        GameObject visuals = new GameObject("EnemyVisuals");
        visuals.transform.SetParent(transform, false);
        visuals.transform.rotation = Quaternion.identity;
        visuals.transform.localScale = Vector3.one;
        visualAnchor = visuals.transform;

        BuildHealthBar(new Color(0.95f, 0.33f, 0.22f), layerId, baseOrder + 20);
    }

    /// <summary>头顶血条：深褐底 + 暖红填充，受击时短暂出现。</summary>
    private void BuildHealthBar(Color color, int layerId, int order)
    {
        GameObject root = new GameObject("HealthBar");
        root.transform.SetParent(visualAnchor != null ? visualAnchor : transform, false);
        root.transform.localPosition = new Vector3(0f, 1.16f, 0f);

        GameObject bg = new GameObject("BG");
        bg.transform.SetParent(root.transform, false);
        bg.transform.localScale = new Vector3(0.82f, 0.12f, 1f);
        hpBarBg = bg.AddComponent<SpriteRenderer>();
        hpBarBg.sprite = BarSprite;
        hpBarBg.color = new Color(0.14f, 0.09f, 0.07f, 0.6f);
        hpBarBg.sortingLayerID = layerId;
        hpBarBg.sortingOrder = order;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(root.transform, false);
        fill.transform.localScale = new Vector3(BarFullWidth, BarHeight, 1f);
        hpBarFill = fill.AddComponent<SpriteRenderer>();
        hpBarFill.sprite = BarSprite;
        hpBarFill.color = color;
        hpBarFill.sortingLayerID = layerId;
        hpBarFill.sortingOrder = order + 1;

        RefreshHealthBar();
        SetHealthBarVisible(false);
    }

    /// <summary>血条只做左端对齐伸缩，宽度 = 剩余血量比例。</summary>
    private void RefreshHealthBar()
    {
        if (hpBarFill == null) return;

        float ratio = Mathf.Clamp01(HealthValue / Mathf.Max(1f, maxHealth));
        float width = Mathf.Max(0.0001f, BarFullWidth * ratio);
        hpBarFill.transform.localScale = new Vector3(width, BarHeight, 1f);
        hpBarFill.transform.localPosition = new Vector3(-BarFullWidth * 0.5f + width * 0.5f, 0f, 0f);
    }

    private void SetHealthBarVisible(bool visible)
    {
        if (hpBarBg != null) hpBarBg.enabled = visible;
        if (hpBarFill != null) hpBarFill.enabled = visible;
    }

    /// <summary>受击后亮出血条，两秒没再挨打就收起，免得满屏敌人头顶全是条。</summary>
    private void ShowHealthBar()
    {
        if (hpBarBg == null) EnsureVisuals();
        if (hpBarBg == null) return;

        RefreshHealthBar();
        SetHealthBarVisible(true);
        hpBarHideAt = Time.time + 2f;
    }

    /// <summary>血条自动收起；容器每帧拉回正面，Sprite 不会跟着躺平。</summary>
    private void UpdateVisuals()
    {
        // 父节点若被寻路/翻转改动旋转，这里每帧把容器拉回正面
        if (visualAnchor != null && visualAnchor.rotation != Quaternion.identity)
        {
            visualAnchor.rotation = Quaternion.identity;
        }

        if (hpBarBg != null && hpBarBg.enabled && Time.time > hpBarHideAt)
        {
            SetHealthBarVisible(false);
        }
    }

    /// <summary>受击时填充条闪白一下。</summary>
    private IEnumerator BarFlash()
    {
        if (hpBarFill == null) yield break;

        Color original = hpBarFill.color;
        hpBarFill.color = Color.white;
        yield return new WaitForSeconds(0.07f);
        if (hpBarFill != null) hpBarFill.color = original;
    }

    private const float BarFullWidth = 0.74f;
    private const float BarHeight = 0.07f;

    private static Sprite barSprite;

    /// <summary>血条用的纯白方块，运行时生成一次给所有敌人共用。</summary>
    private static Sprite BarSprite
    {
        get
        {
            if (barSprite == null)
            {
                const int size = 8;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                texture.SetPixels(pixels);
                texture.Apply();
                texture.filterMode = FilterMode.Bilinear;
                barSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            }

            return barSprite;
        }
    }

    /// <summary>统一受伤入口：每次受击亮血条并闪一下；倍率已在攻击方结算完。</summary>
    internal void ApplyDamage(float baseDamage)
    {
        if (baseDamage <= 0f) return;
        HealthValue -= baseDamage;
        ShowHealthBar();
        StartCoroutine(BarFlash());
    }

    private void Update()
    {
        // 沙暴中敌人顺风加速；倍率每帧写入，状态切换自动生效
        if (pathFinding != null)
        {
            float speedMul = DesertGame.Instance != null ? DesertGame.Instance.EnemySpeedMultiplier : 1f;
            pathFinding.maxSpeed = baseSpeed * speedMul;
        }

        ManagerLocation();
        UpdateVisuals();

        if (moveHome)
        {
            if (walk)
            {
                animationController.AnimationState.SetAnimation(0, "walk", true);
                dead = true;
                attack = true;
                idle = true;
                walk = false;
            }

            destinationSetter.target = PositionFollow.transform;
            destinationSetter.enabled = true;
        }
        else
        {
            if (TargetClose != null)
            {
                destinationSetter.target = TargetClose.transform;            
            }
        }

        // 用 defeated 防止同一帧重复结算（原逻辑每帧满足 HealthValue<=0 都会触发）
        if (HealthValue <= 0 && !defeated)
        {
            defeated = true;

            LevelManager Manager = FindAnyObjectByType<LevelManager>();
            if (Manager != null)
            {
                // 击杀回能：平静 3、沙暴 6（风险换收益）
                int reward = DesertGame.Instance != null ? DesertGame.Instance.KillEnergyReward : 1;
                if (Manager.TotalRound < Manager.EnergyCap)
                {
                    Manager.TotalRound = Mathf.Min(Manager.EnergyCap, Manager.TotalRound + reward);
                    int puffs = Mathf.Min(reward, 2);
                    for (int i = 0; i < puffs; i++)
                    {
                        (Instantiate(EffectEnergy, transform.position, EffectEnergy.transform.rotation) as GameObject).transform.SetParent(FindAnyObjectByType<PoolEffect>().transform);
                    }
                }
                Manager.OnEnemyDefeated();
            }
            Destroy(gameObject);
        }
    }

    void ManagerLocation()
    {
        closestObject = null;
        float closestDistance = minDistance;

        foreach (string tag in tagsToSearch)
        {
            GameObject[] taggedObjects = GameObject.FindGameObjectsWithTag(tag);

            foreach (GameObject taggedObject in taggedObjects)
            {
                float distance = Vector2.Distance(transform.position, taggedObject.transform.position);

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestObject = taggedObject;
                }
            }
        }

        if (closestObject != null)
        {
            TargetClose = closestObject;
            Debug.DrawLine(transform.position, closestObject.transform.position, Color.red);
            foundClosestObject = true; // Set the flag to true when the closest object is found
            moveHome = false;
        }
        else
        {
            foundClosestObject = false;
            moveHome = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (attack)
            {
                LevelManager Manager = FindAnyObjectByType<LevelManager>();
                if (Manager.TotalRound < Manager.EnergyCap)
                {
                    (Instantiate(EffectEnergy, transform.position, EffectEnergy.transform.rotation) as GameObject).transform.SetParent(FindAnyObjectByType<PoolEffect>().transform);
                    Manager.TotalRound += 1;
                }
                HealthValue -= 10;
                ShowHealthBar();
                animationController.AnimationState.SetAnimation(0, "attack", true);
                walk = true;
                idle = true;
                dead = true;
                attack = false;
            }
        }
        if (collision.CompareTag("Barel"))
        {
            if (attack)
            {
                HealthValue -= 10;
                ShowHealthBar();
                animationController.AnimationState.SetAnimation(0, "attack", true);
                walk = true;
                idle = true;
                dead = true;
                attack = false;
            }
        }
        if (collision.CompareTag("Bullet"))
        {
            GetComponent<AudioSource>().Play();

            // 子弹伤害在发射时已算好（含合成等级与沙暴远程减半）
            ProjectileDamage projectile = collision.GetComponent<ProjectileDamage>();
            float damage = projectile != null ? projectile.Damage : 5f;
            ApplyDamage(damage);

            GetComponentInChildren<Animator>().Play("AnimationMaterial");
            Destroy(collision.gameObject);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            CurrentAttack -= 1;
            if (attack)
            {
                HealthValue -= 10;
                ShowHealthBar();
                animationController.AnimationState.SetAnimation(0, "attack", true);
                walk = true;
                idle = true;
                dead = true;
                attack = false;
            }
        }
        if (collision.CompareTag("Barel"))
        {
            if (attack)
            {
                HealthValue -= 10;
                ShowHealthBar();
                animationController.AnimationState.SetAnimation(0, "attack", true);
                walk = true;
                idle = true;
                dead = true;
                attack = false;
            }
        }
    }

    [Header("Position Manager")]
    private GameObject PositionFollow;
    private GameObject TargetClose;
    private GameObject closestObject;
}
