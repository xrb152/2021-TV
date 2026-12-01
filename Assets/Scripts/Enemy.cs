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

    // 七色轮转：每个敌人自带颜色，头顶色珠让玩家可以观察并切色
    internal int ColorIndex = -1;
    private SpriteRenderer colorBadge;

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

    /// <summary>按本关已解锁的颜色数随机上色，并在头顶挂一个色珠。</summary>
    private void AssignRainbowColor()
    {
        RainbowGame rainbow = RainbowGame.Instance != null ? RainbowGame.Instance : RainbowGame.Ensure();
        int paletteSize = rainbow != null ? Mathf.Max(1, rainbow.PaletteSize) : 2;
        ColorIndex = Random.Range(0, paletteSize);

        GameObject badge = new GameObject("ColorBadge");
        badge.transform.SetParent(transform, false);
        badge.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        badge.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
        colorBadge = badge.AddComponent<SpriteRenderer>();
        colorBadge.sprite = RainbowGame.DotSprite;
        colorBadge.color = RainbowGame.Palette[ColorIndex];
        colorBadge.sortingOrder = 20;
    }

    /// <summary>按攻击者颜色结算伤害：同色 2.2 倍，异色 0.4 倍。</summary>
    internal void ApplyRainbowDamage(float baseDamage, int attackerColorIndex)
    {
        if (ColorIndex < 0) AssignRainbowColor();
        bool sameColor = attackerColorIndex == ColorIndex;
        HealthValue -= baseDamage * (sameColor ? 2.2f : 0.4f);

        RainbowGame rainbow = RainbowGame.Instance;
        if (rainbow != null)
        {
            rainbow.RegisterHit(sameColor);
            if (sameColor && colorBadge != null) StartCoroutine(BadgeFlash());
        }
    }

    /// <summary>彩虹波伤害无视颜色，始终全额结算。</summary>
    internal void ApplyWaveDamage(float amount)
    {
        HealthValue -= amount;
        if (colorBadge != null) StartCoroutine(BadgeFlash());
    }

    private IEnumerator BadgeFlash()
    {
        if (colorBadge == null) yield break;
        Color original = colorBadge.color;
        colorBadge.color = Color.white;
        yield return new WaitForSeconds(0.1f);
        if (colorBadge != null) colorBadge.color = original;
    }

    private void Update()
    {
        ManagerLocation();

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
