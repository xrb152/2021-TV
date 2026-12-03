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
    private bool defeated = false;  // 彩虹闯关：死亡结算只做一次

    // 七色轮转：颜色用「脚下光环 + 头顶彩色血条」双重表达，远看近看都分得清
    internal int ColorIndex = -1;
    private Transform visualAnchor;        // 世界朝向的容器，抵消预制体根节点的 -90°X
    private SpriteRenderer colorRing;      // 脚下光环
    private SpriteRenderer hpBarBg;        // 血条底
    private SpriteRenderer hpBarFill;      // 血条填充，颜色即敌人颜色
    private float maxHealth = 70f;
    private float hpBarHideAt;             // 血条自动收起的时间点
    private float ringPhase;               // 呼吸相位，避免所有敌人整齐脉动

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
    }

    private void Start()
    {
        animationController.AnimationState.SetAnimation(0, "walk", true);
        pathFinding.endReachedDistance = managerPosition.StopDistance;
        PositionFollow = managerPosition.ListPosition[Random.Range(0, managerPosition.ListPosition.Length)].gameObject;
        AssignRainbowColor();
    }

    /// <summary>按本关已解锁的颜色数随机上色，脚下挂颜色光环、头顶挂同色血条。</summary>
    private void AssignRainbowColor()
    {
        // 已经建过视觉件就不再重复挂（Start 与首次受击都可能触发）
        if (colorRing != null) return;

        RainbowGame rainbow = RainbowGame.Instance != null ? RainbowGame.Instance : RainbowGame.Ensure();
        int paletteSize = rainbow != null ? Mathf.Max(1, rainbow.PaletteSize) : 2;
        ColorIndex = Random.Range(0, paletteSize);
        Color color = RainbowGame.Palette[ColorIndex];
        maxHealth = Mathf.Max(1f, HealthValue);
        ringPhase = Random.Range(0f, Mathf.PI * 2f);

        // 跟骨骼用同一个排序层，光环压一层在脚下、血条抬到头顶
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
        GameObject visuals = new GameObject("ColorVisuals");
        visuals.transform.SetParent(transform, false);
        visuals.transform.rotation = Quaternion.identity;
        visuals.transform.localScale = Vector3.one;
        visualAnchor = visuals.transform;

        GameObject ring = new GameObject("ColorRing");
        ring.transform.SetParent(visualAnchor, false);
        // 略微拉近镜头，和角色同 sortingOrder 时靠距离赢过路面
        ring.transform.localPosition = new Vector3(0f, 0.03f, -0.05f);
        ring.transform.localScale = new Vector3(0.85f, 0.32f, 1f);
        colorRing = ring.AddComponent<SpriteRenderer>();
        colorRing.sprite = RainbowGame.DotSprite;
        colorRing.color = new Color(color.r, color.g, color.b, 0.6f);
        colorRing.sortingLayerID = layerId;
        colorRing.sortingOrder = baseOrder;

        BuildHealthBar(color, layerId, baseOrder + 20);
    }

    /// <summary>头顶血条：深色底 + 敌人色填充，受击时短暂出现。</summary>
    private void BuildHealthBar(Color color, int layerId, int order)
    {
        GameObject root = new GameObject("ColorHealthBar");
        root.transform.SetParent(visualAnchor != null ? visualAnchor : transform, false);
        root.transform.localPosition = new Vector3(0f, 1.16f, 0f);

        GameObject bg = new GameObject("BG");
        bg.transform.SetParent(root.transform, false);
        bg.transform.localScale = new Vector3(0.82f, 0.12f, 1f);
        hpBarBg = bg.AddComponent<SpriteRenderer>();
        hpBarBg.sprite = BarSprite;
        hpBarBg.color = new Color(0.12f, 0.10f, 0.16f, 0.55f);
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

    /// <summary>受击后亮出血条，两秒没再挨打就收起，免得 13 个敌人头顶全是条。</summary>
    private void ShowHealthBar()
    {
        if (hpBarBg == null) return;

        RefreshHealthBar();
        SetHealthBarVisible(true);
        hpBarHideAt = Time.time + 2f;
    }

    /// <summary>光环呼吸 + 血条自动收起。</summary>
    private void UpdateColorVisuals()
    {
        // 父节点若被寻路/翻转改动旋转，这里每帧把容器拉回正面，Sprite 不会跟着躺平
        if (visualAnchor != null && visualAnchor.rotation != Quaternion.identity)
        {
            visualAnchor.rotation = Quaternion.identity;
        }

        if (colorRing != null)
        {
            float wave = Mathf.Sin(Time.time * 2.6f + ringPhase);
            float scale = 1f + wave * 0.06f;
            colorRing.transform.localScale = new Vector3(0.85f * scale, 0.32f * scale, 1f);

            Color ringColor = colorRing.color;
            ringColor.a = 0.45f + wave * 0.12f;
            colorRing.color = ringColor;
        }

        if (hpBarBg != null && hpBarBg.enabled && Time.time > hpBarHideAt)
        {
            SetHealthBarVisible(false);
        }
    }

    /// <summary>同色命中时整体闪白一下，现在闪的是光环和血条。</summary>
    private IEnumerator ColorFlash()
    {
        if (colorRing == null) yield break;

        Color ringOriginal = colorRing.color;
        Color fillOriginal = hpBarFill != null ? hpBarFill.color : ringOriginal;

        colorRing.color = Color.white;
        if (hpBarFill != null) hpBarFill.color = Color.white;
        yield return new WaitForSeconds(0.08f);

        if (colorRing != null) colorRing.color = ringOriginal;
        if (hpBarFill != null) hpBarFill.color = fillOriginal;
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

    /// <summary>同色命中倍率。</summary>
    internal const float SameColorMultiplier = 2.2f;
    /// <summary>
    /// 异色倍率。原来是 0.4，等于场上 N 色敌人只有 1/N 打得动，
    /// 玩家被迫高频切色；提到 0.85 后不切色也能正常输出，切对色是加速而不是生死线。
    /// </summary>
    internal const float WrongColorMultiplier = 0.85f;

    /// <summary>按攻击者颜色结算伤害：同色 2.2 倍，异色 0.85 倍。</summary>
    internal void ApplyRainbowDamage(float baseDamage, int attackerColorIndex)
    {
        if (ColorIndex < 0) AssignRainbowColor();
        bool sameColor = attackerColorIndex == ColorIndex;
        HealthValue -= baseDamage * (sameColor ? SameColorMultiplier : WrongColorMultiplier);

        RainbowGame rainbow = RainbowGame.Instance;
        if (rainbow != null) rainbow.RegisterHit(sameColor);

        ShowHealthBar();
        if (sameColor) StartCoroutine(ColorFlash());
    }

    /// <summary>彩虹波伤害无视颜色，始终全额结算。</summary>
    internal void ApplyWaveDamage(float amount)
    {
        HealthValue -= amount;
        ShowHealthBar();
    }

    private void Update()
    {
        ManagerLocation();
        UpdateColorVisuals();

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

        // 彩虹闯关：用 defeated 防止同一帧重复结算（原逻辑每帧满足 HealthValue<=0 都会触发）
        if (HealthValue <= 0 && !defeated)
        {
            defeated = true;
            RainbowGame rainbow = RainbowGame.Instance;
            if (rainbow != null) rainbow.RegisterKill(ColorIndex);

            LevelManager Manager = FindAnyObjectByType<LevelManager>();
            if (Manager != null)
            {
                if (Manager.TotalRound < Manager.EnergyCap)
                {
                    (Instantiate(EffectEnergy, transform.position, EffectEnergy.transform.rotation) as GameObject).transform.SetParent(FindAnyObjectByType<PoolEffect>().transform);
                    Manager.TotalRound += 1;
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

            // 七色轮转：子弹颜色决定伤害倍率，只有同色命中才回能
            RainbowBullet rainbowBullet = collision.GetComponent<RainbowBullet>();
            int bulletColor = rainbowBullet != null ? rainbowBullet.ColorIndex : -1;
            float bulletDamage = rainbowBullet != null ? rainbowBullet.Damage : 5f;
            ApplyRainbowDamage(bulletDamage, bulletColor);

            LevelManager Manager = FindAnyObjectByType<LevelManager>();
            if (bulletColor == ColorIndex && Manager != null && Manager.TotalRound < Manager.EnergyCap)
            {
                (Instantiate(EffectEnergy, transform.position, EffectEnergy.transform.rotation) as GameObject).transform.SetParent(FindAnyObjectByType<PoolEffect>().transform);
                Manager.TotalRound += 1;
            }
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
