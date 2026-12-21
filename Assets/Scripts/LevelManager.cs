using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Pathfinding;
using UnityEngine;
using TMPro;

public class LevelManager : MonoBehaviour
{
    [Header("Manager Controller")]
    public AstarPath FinderManager;
    public PoolAlly AllyManager;

    [Header("Controller UI")]
    public TextMeshProUGUI ValueActive;
    public TextMeshProUGUI UILevel;

    [Header("UI Bars")]
    public Image BarFilling;

    [Header("Objects")]
    public GameObject CloudUI;

    [Header("Audio Source")]
    public AudioSource Whoosh;
    public AudioSource WinSound;
    public AudioSource LoseSound;

    [Header("Integer Controller")]
    internal int TotalRound = 130;
    /// <summary>
    /// 下一手的放置单价：选中单位时重置为 6 / 13 / 30，
    /// 同一次选中里每放一个就减 1（滑动连放越放越便宜），最小到 1，不会免费。
    /// </summary>
    internal int CurrentFactor = 0;
    /// <summary>选中单位的原始单价，与 CurrentFactor 同值，保留给外部读取。</summary>
    internal int TotalMover = 0;
    internal int StartMoving = 0;

    // 四色轮转：连击、切色与彩虹波统一由 RainbowGame 结算，
    // 本类只保留本关能量与关卡推进，避免两套机制叠加。
    [Header("彩虹闯关")]
    internal int EnergyCap = 130;

    [Header("Internal Objects")]
    private Camera mainCamera;

    [Header("Floating Controller")]
    internal float DistanceBtw = 0.7f;

    [Header("Boolean Manager")]
    internal bool CheckClicked = false;
    internal bool StartPooling = false;
    internal bool AutorizatedSpawn = true;
    internal bool SpawnAuto = false;
    internal bool AccebeltityToTouch = true;
    internal bool SelectedMode = false;
    internal bool EnemyItsIN = false;
    internal bool EnemyEnterd = false;
    internal bool FinishGame = true;
    // 本次按下从已放置单位上起手 → 整段拖动都当刷子用，不落子
    private bool paintingStroke = false;
    private UnitColor paintLastUnit;   // 上一次刷到的单位，用来判断「划进新的一只」

    // 沙丘合成塔：长按同一只「同色同型」单位满 0.5 秒，升 1 级
    private const float MergeHoldTime = 0.5f;
    private UnitColor mergeHoldUnit;   // 当前压着的那只（换目标重新计时）
    private float mergeHoldStart;
    private bool mergeDone;            // 本次按压已升过级，松手前不重复触发

    [Header("Strings Controller")]
    internal string CurrentMode = "";
    internal string SpawnLocation = "";

    [Header("Internal UI")]
    internal Image UIActivation;

    [Header("UI Showing")]
    internal Sprite UIInactive;

    [Header("Objects Controller")]
    public GameObject UIShowing;
    private void Start()
    {
        // 四色轮转：先建轮盘，后续敌人生成时才能读到本关已解锁的颜色数
        RainbowGame.Ensure();

        // 彩虹闯关：每关能量上限随关卡小幅增长（110 → 130），
        // 让后段关卡有更多布置余地，同时保持关卡之间的节奏差异。
        int level = PlayerPrefs.GetInt("Level") + 1;
        EnergyCap = Mathf.Clamp(110 + level * 5, 110, 130);
        TotalRound = EnergyCap;
        StartMoving = TotalRound;
        CloudUI.gameObject.SetActive(true);StartCoroutine(LoadingInactive());
        UILevel.text = "第 " + level + " 关";
        FinderManager.scanOnStartup = true;
        FinderManager.Scan();
        mainCamera = Camera.main;
    }
    private void Update()
    {
        if ((Input.GetMouseButtonUp(0)))
        {
            CheckClicked = false;
            StartPooling = false;
            AutorizatedSpawn = true;
            SpawnAuto = false;
            // 抬手时无条件收笔：即使手指停在底部 UI 禁区里也要能结束刷色
            paintingStroke = false;
            Whoosh.Stop();
        }
        Vector2 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        // 设置面板打开时不响应操作；按住 Dron（看广告回能量）时不响应，避免顺带丢出一颗子弹
        if (mousePosition.y > -5.883055f
            && FindAnyObjectByType<ComponentnUI>().CheckSettings == false
            && EnergyManager.IsPointerOverEnergy == false
            && (RainbowGame.Instance == null || !RainbowGame.Instance.PointerOnWheel))
        {
            // 刷色不依赖「已选中塔型」，放在 SelectedMode 门控外面，
            // 玩家不用先点一个塔才能改色。
            if (AccebeltityToTouch) HandlePaintStroke();

            if (AccebeltityToTouch && SelectedMode)
            {
                ManagerMouseClickable(); ManagerUI();
                if (PooledObjects != null)
                {
                    // 能量必须够支付「本次放置单价」才允许落子。
                    // 原判定是 TotalRound >= 1，导致只剩 1 点能量也能放下 30 点的远程单位。
                    if (CurrentFactor > 0 && TotalRound >= CurrentFactor)
                    {
                        if (StartPooling) { StartPoolingObjects(); }
                        if (TotalRound < 0) { TotalRound = 0; }
                    }
                    else if (UIActivation != null)
                    {
                        UIActivation.sprite = UIInactive;
                        UIActivation.transform.localScale = new Vector3(1, 1, 1);
                    }
                }
            }
        }
        if (EnemyItsIN) { Debug.Log("You Lose"); }

    }

    /// <summary>
    /// 敌人被击败时由 Enemy 调用（回能与特效已在 Enemy 内完成）。
    /// 连击、切色与彩虹波统一由 RainbowGame 负责，这里只刷新 HUD。
    /// </summary>
    internal void OnEnemyDefeated()
    {
        RefreshHUD();
    }

    /// <summary>供 RainbowGame 的彩虹波回能后刷新 HUD。</summary>
    internal void RefreshHUD()
    {
        ManagerUI();
    }
    private void LateUpdate()
    {
        if (EnemyEnterd)
        {
            GameObject[] EnemyCalculated = GameObject.FindGameObjectsWithTag("Enermy");
            if(EnemyCalculated.Length == 0)
            {
                Finish(true);
            }
        }   
    }
    internal void Finish(bool Win)
    {
        if (Win && FinishGame)
        {
            WinSound.Play();
            if(PlayerPrefs.GetInt("Level") > 2)
            {
                PlayerPrefs.SetInt("Level", PlayerPrefs.GetInt("Level") + 1);
                UIShowing.SetActive(true);
            }
            else
            {
                PlayerPrefs.SetInt("Level", PlayerPrefs.GetInt("Level") + 1);
                StartCoroutine(FinishGameLoading());
                CloudUI.SetActive(true);
                CloudUI.gameObject.GetComponent<Animator>().Play("CloudPos 0");
            }
            FinishGame = false;
            ShowInterstitialAd("关卡胜利");
        }
        if(Win == false && FinishGame)
        {
            LoseSound.Play();
            StartCoroutine(FinishGameLoading());
            CloudUI.SetActive(true);
            CloudUI.gameObject.GetComponent<Animator>().Play("CloudPos 0");
            FinishGame = false;
            ShowInterstitialAd("关卡失败");
        }
    }

    /// <summary>
    /// 胜利 / 失败时展示插屏广告。
    /// 展示时机放在结算面板弹出之后，避免广告盖住结算动画；
    /// 具体能否展示由 AdManager 内部判断（模块启动 15 秒内、两次间隔 30 秒内会自动跳过）。
    /// </summary>
    private void ShowInterstitialAd(string reason)
    {
        AdManager ad = AdManager.Instance;
        if (ad == null)
        {
            Debug.LogWarning($"[广告] {reason}：场景中没有 AdManager，跳过插屏广告");
            return;
        }

        Debug.Log($"[广告] {reason}，请求插屏广告");
        ad.ShowInterstitialAd();
    }
    IEnumerator FinishGameLoading()
    {
        yield return new WaitForSeconds(1.5f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex - 1);
    }
    public void ClickCheckNot(bool CheckA)
    {
        Debug.Log("Clicked");
        AccebeltityToTouch = !CheckA;
    }

    /// <summary>
    /// 把当前关卡能量条加满到本关上限（StartMoving）。
    /// 供看广告奖励等外部逻辑调用。
    /// </summary>
    public void FillEnergy()
    {
        // StartMoving 是本关开始时的初始能量，即能量上限；兜底用关卡配置值
        int max = StartMoving > 0 ? StartMoving : TotalRound;
        if (max <= 0) max = EnergyCap > 0 ? EnergyCap : 130;
        TotalRound = max;

        // 若当前处于"子弹耗尽"的临界状态，恢复可继续放置
        if (TotalRound >= 1)
        {
            AutorizatedSpawn = true;
        }

        // 立即刷新能量条与数值显示
        if (BarFilling != null && ValueActive != null)
        {
            ManagerUI();
        }
        Debug.Log($"[奖励] 能量已加满: {TotalRound}/{max}");
    }
    void ManagerUI()
    {
        if (BarFilling == null || ValueActive == null) return;
        BarFilling.fillAmount = Mathf.Clamp01((float)TotalRound / Mathf.Max(1, StartMoving));
        // 连击与当前色由 RainbowStatus 单独显示，能量条只负责数值
        ValueActive.text = TotalRound + "/" + StartMoving;
    }
    /// <summary>
    /// 拖拽刷色：从已放置单位上按下后，整段拖动都把划过的单位改成当前色。
    ///
    /// 为什么这么改：颜色定格在单位上之后，「想让一片单位换色」原本要点 N 次，
    /// 塔一多就是上百次点击。改成按住划过去，一次拖动解决一片。
    /// 两套操作靠落点区分 —— 落在单位上是刷子，落在空地/地面是放塔 —— 玩家不用记按键。
    /// </summary>
    private void HandlePaintStroke()
    {
        Vector2 pointer = mainCamera.ScreenToWorldPoint(Input.mousePosition);

        if (Input.GetMouseButtonDown(0))
        {
            UnitColor pressed = FindUnitAt(pointer);

            // 落在单位上 = 刷子，不管它当前是什么颜色。
            // 规则要简单到不用记：单位上是刷，空地/地面是放塔。
            // 若只在「颜色不同」时才进刷色，玩家会遇到「有时能刷有时变成放塔」的迷惑。
            if (pressed != null)
            {
                // 长按合成只认「按下时本来就同色」的单位：
                // 异色单位这一下只会被刷成当前色，松手再按住才进升级，
                // 这样「同色才能合成」是真的有代价，不是按一下就自动同色。
                RainbowGame rainbow = RainbowGame.Instance;
                bool wasSameColor = rainbow != null && pressed.ColorIndex == rainbow.CurrentColorIndex;
                mergeHoldUnit = wasSameColor ? pressed : null;
                mergeHoldStart = Time.time;
                mergeDone = false;

                paintingStroke = true;
                paintLastUnit = null;

                if (pressed.PaintCurrent())
                {
                    if (Whoosh != null) Whoosh.Play();

                    if (rainbow != null)
                    {
                        rainbow.ShowHint("刷色：" + RainbowGame.PaletteNames[rainbow.CurrentColorIndex]
                            + " · 同色伤害 ×" + Enemy.SameColorMultiplier.ToString("0.0"));
                    }
                }

                CheckClicked = false;
                StartPooling = false;
            }
            return;
        }

        if (!Input.GetMouseButton(0))
        {
            paintingStroke = false;
            paintLastUnit = null;
            mergeHoldUnit = null;
            mergeDone = false;
            return;
        }

        if (!paintingStroke) return;

        // 划过哪刷到哪
        UnitColor dragging = FindUnitAt(pointer);
        if (dragging != null)
        {
            dragging.PaintCurrent();
            // 只在划到「新的一只」时弹脉冲，停在同一只上不会一直放大
            if (dragging != paintLastUnit) dragging.Pulse();
        }
        paintLastUnit = dragging;

        // 长按合成：一直压在同一只同色同型单位上满 0.5 秒 → 升 1 级。
        // 中途划到别的单位就取消本次长按（换目标要重新计时）。
        if (!mergeDone && mergeHoldUnit != null)
        {
            if (dragging != mergeHoldUnit)
            {
                mergeHoldUnit = null;
            }
            else if (Time.time - mergeHoldStart >= MergeHoldTime)
            {
                mergeDone = true;
                TryUpgradeUnit(mergeHoldUnit);
            }
        }

        // 刷色这一段不落子、不播放置音效（起手时播过一次就够了）
        CheckClicked = false;
        StartPooling = false;
    }

    /// <summary>当前选中的塔型：0 路障 / 1 近战 / 2 远程，没选返回 -1。</summary>
    private int SelectedKind()
    {
        if (AllyManager == null || PooledObjects == null) return -1;
        if (AllyManager.ListBarrel != null && System.Array.IndexOf(AllyManager.ListBarrel, PooledObjects) >= 0) return 0;
        if (AllyManager.ListAllyMelee != null && System.Array.IndexOf(AllyManager.ListAllyMelee, PooledObjects) >= 0) return 1;
        if (AllyManager.ListAllyRange != null && System.Array.IndexOf(AllyManager.ListAllyRange, PooledObjects) >= 0) return 2;
        return -1;
    }

    /// <summary>某类单位在 PoolAlly 里的外观数组（下标 = 升级后的外观索引）。</summary>
    private GameObject[] KindArray(int kind)
    {
        if (AllyManager == null) return null;
        if (kind == 0) return AllyManager.ListBarrel;
        if (kind == 1) return AllyManager.ListAllyMelee;
        if (kind == 2) return AllyManager.ListAllyRange;
        return null;
    }

    /// <summary>
    /// 沙丘合成塔：把一只同色同型的已放置单位升 1 级（消耗一次当前档位能量）。
    /// 升级 = 换成 PoolAlly 里下一套外观 + 等级 +1；四色倍率照常按升级后的颜色结算。
    /// </summary>
    private bool TryUpgradeUnit(UnitColor target)
    {
        if (target == null) return false;

        RainbowGame rainbow = RainbowGame.Instance;
        MergeUnit merge = target.GetComponent<MergeUnit>();
        if (merge == null) return false;

        if (merge.Level >= MergeUnit.MaxLevel)
        {
            if (rainbow != null) rainbow.ShowHint("已是最高等级 Lv" + MergeUnit.MaxLevel);
            return false;
        }

        // 必须同型：要先选中对应塔型（按钮决定的当前放置单位）
        if (!SelectedMode)
        {
            if (rainbow != null) rainbow.ShowHint("先点选塔型，再长按同色单位合成");
            return false;
        }

        int kind = SelectedKind();
        if (kind < 0 || kind != merge.Kind)
        {
            if (rainbow != null) rainbow.ShowHint("先选中同类型塔，再长按合成");
            return false;
        }

        if (rainbow != null && target.ColorIndex != rainbow.CurrentColorIndex)
        {
            rainbow.ShowHint("只能合成同色单位");
            return false;
        }

        if (CurrentFactor <= 0 || TotalRound < CurrentFactor)
        {
            if (rainbow != null) rainbow.ShowHint("能量不足，无法合成");
            return false;
        }

        GameObject[] arr = KindArray(kind);
        if (arr == null || arr.Length == 0) return false;

        // 外观沿数组往后走一格，走到底就停在最后一个（数值仍继续成长）
        int nextIndex = Mathf.Min(merge.Index + 1, arr.Length - 1);
        GameObject nextPrefab = arr[nextIndex];
        if (nextPrefab == null) return false;

        int newLevel = merge.Level + 1;
        int colorIndex = target.ColorIndex;
        Vector3 at = target.transform.position;
        Transform parent = target.transform.parent;
        // 沿用旧单位的朝向/翻面，别照 prefab 资源自带的来
        Quaternion rot = target.transform.rotation;
        Vector3 scale = target.transform.localScale;

        Destroy(target.gameObject);

        GameObject upgraded = Instantiate(nextPrefab, at, rot);
        if (parent != null) upgraded.transform.SetParent(parent);
        upgraded.transform.localScale = new Vector3(
            Mathf.Sign(scale.x == 0f ? 1f : scale.x) * Mathf.Abs(nextPrefab.transform.localScale.x),
            Mathf.Abs(nextPrefab.transform.localScale.y),
            Mathf.Abs(nextPrefab.transform.localScale.z));

        // 新实例要重新挂颜色与合成数据（两者都是运行时 AddComponent 的，prefab 本身没有）
        UnitColor.AttachTo(upgraded);
        UnitColor upgradedColor = upgraded.GetComponent<UnitColor>();
        if (upgradedColor != null) upgradedColor.Paint(colorIndex);

        MergeUnit unit = upgraded.GetComponent<MergeUnit>();
        if (unit == null) unit = upgraded.AddComponent<MergeUnit>();
        unit.Kind = kind;
        unit.Index = nextIndex;
        unit.Level = newLevel;
        unit.ApplyHealth();
        unit.PlayPop();

        // 与"新放一个单位"同价：升级一次扣当前这一档的能量
        if (Whoosh != null) Whoosh.Play();
        TotalRound -= CurrentFactor;
        CurrentFactor -= 1;
        AutorizatedSpawn = false;
        OldObject = upgraded.transform;
        ManagerUI();

        if (rainbow != null)
        {
            rainbow.ShowHint("合成成功 Lv" + newLevel + " · 伤害 ×" + MergeUnit.DamageFor(newLevel).ToString("0.0"));
        }
        return true;
    }

    void ManagerMouseClickable()
    {
        // 刷色期间锁死放置，避免手指划过空地时顺带丢出单位
        if (paintingStroke)
        {
            CheckClicked = false;
            StartPooling = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (CurrentFactor > 0 && TotalRound >= CurrentFactor)
            {
                CheckClicked = true;
                StartPooling = true;
            }
        }
        else if(TotalRound <= 0) { CheckClicked = false; }
        if(Input.GetMouseButtonUp(0))
        {
            CheckClicked = false; StartPooling = false;
        }
        if (CheckClicked)
        {
            Vector2 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            Collider2D colliderHit = Physics2D.OverlapPoint(mousePosition);
            if (colliderHit != null)
            {
                if (colliderHit.tag == "Ground")
                {
                    CurrentMode = "Ground";
                    StartPooling = true;
                }
                else if (colliderHit.tag == "MoveStraight")
                {
                    CurrentMode = "MoveStraight";
                    StartPooling = true;
                }
            }
        }
    }
    void StartPoolingObjects()
    {
        // 兜底：单价付不起就直接返回，防止任何路径绕过上面的能量检查
        if (CurrentFactor <= 0 || TotalRound < CurrentFactor) return;

        Vector2 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        Collider2D colliderHit = Physics2D.OverlapPoint(mousePosition);
        if (colliderHit != null)
        {
            if (colliderHit.tag == CurrentMode)
            {
                if (AutorizatedSpawn == true)
                {
                    Whoosh.Play();
                    if (OldObject != null && Vector2.Distance(OldObject.position, mousePosition) > DistanceBtw)
                    {
                        OldObject = SpawnUnit(mousePosition).transform;
                        TotalRound -= CurrentFactor;
                        CurrentFactor -= 1;
                        AutorizatedSpawn = false;
                    }
                    if (OldObject == null && SpawnAuto == false)
                    {
                        OldObject = SpawnUnit(mousePosition).transform;
                        TotalRound -= CurrentFactor;
                        CurrentFactor -= 1;
                        AutorizatedSpawn = false;
                        SpawnAuto = true;
                    }
                }
            }
            else if (colliderHit.tag == CurrentMode)
            {
                if (AutorizatedSpawn == true)
                {
                    Whoosh.Play();
                    if (OldObject != null && Vector2.Distance(OldObject.position, mousePosition) > DistanceBtw)
                    {
                        OldObject = SpawnUnit(mousePosition).transform;
                        TotalRound -= CurrentFactor;
                        CurrentFactor -= 1;
                        AutorizatedSpawn = false;
                    }
                    if (OldObject == null && SpawnAuto == false)
                    {
                        OldObject = SpawnUnit(mousePosition).transform;
                        TotalRound -= CurrentFactor;
                        CurrentFactor -= 1;
                        AutorizatedSpawn = false;
                        SpawnAuto = true;
                    }
                }
            }
            else if (colliderHit != null && colliderHit.tag != "Ground")
            {
                AutorizatedSpawn = true;
            }
        }
    }
    /// <summary>找指针下的已放置单位。地面碰撞体和单位是重叠的，所以取全部再筛。</summary>
    private UnitColor FindUnitAt(Vector2 position)
    {
        Collider2D[] hits = Physics2D.OverlapPointAll(position);
        for (int i = 0; i < hits.Length; i++)
        {
            UnitColor unit = hits[i].GetComponentInParent<UnitColor>();
            if (unit != null) return unit;
        }
        return null;
    }

    /// <summary>
    /// 统一放置入口：实例化后立刻把当前选中的颜色定格到单位上。
    /// 之后玩家再切色，这只单位不会跟着变；想改可以点它，或按住从它上面划过批量刷。
    /// </summary>
    private GameObject SpawnUnit(Vector2 position)
    {
        GameObject unit = Instantiate(PooledObjects, position, PooledObjects.transform.rotation);
        unit.transform.SetParent(GameObject.Find(SpawnLocation).transform);
        UnitColor.AttachTo(unit);

        // 沙丘合成塔：新单位记下类型与外观索引（等级 1），之后同色同型长按可升 1 级
        int kind = SelectedKind();
        MergeUnit merge = unit.AddComponent<MergeUnit>();
        merge.Kind = kind;
        merge.Level = 1;
        GameObject[] kindArr = KindArray(kind);
        merge.Index = kindArr != null ? Mathf.Max(0, System.Array.IndexOf(kindArr, PooledObjects)) : 0;

        // 第一次放单位时解释一下「颜色定格 + 长按合成」，之后不再打扰
        if (PlayerPrefs.GetInt("UnitColorHint", 0) == 0)
        {
            PlayerPrefs.SetInt("UnitColorHint", 1);
            RainbowGame rainbow = RainbowGame.Instance;
            if (rainbow != null) rainbow.ShowHint("按住同色单位 0.5 秒合成升级 · 划过一片可批量改色");
        }

        return unit;
    }

    IEnumerator LoadingInactive()
    {
        yield return new WaitForSeconds(0.4f);
        CloudUI.SetActive(false);
    }

    [Header("Objects Pooling")]
    internal GameObject PooledObjects;

    [Header("Transformer")]
    private Transform OldObject;
}
