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
    internal int CurrentFactor = 0;
    internal int TotalMover = 0;
    internal int StartMoving = 0;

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

    [Header("Strings Controller")]
    internal string CurrentMode = "";
    internal string SpawnLocation = "";

    [Header("合成守卫")]
    [Tooltip("指针离单位多近才算按在它身上")]
    public float MergeRadius = 0.55f;
    [Tooltip("按住多久才触发升级。设 0 就是点一下立刻升级")]
    public float MergeHoldTime = 0.5f;
    [Tooltip("当前选中的单位类型：0=路障 1=近战 2=远程，由 UIManager 按钮设置")]
    internal int CurrentKind = 0;

    /// <summary>当前正按着的同类单位，每帧重新认定；滑开就变 null</summary>
    private MergeUnit HoldTarget;
    /// <summary>开始按住 HoldTarget 的时刻，换目标会重新计时</summary>
    private float HoldStart;
    /// <summary>本次按压已经升过级，按住不放也不会再升</summary>
    private bool MergeDone;
    /// <summary>上一次按下的目标，仅用于打印换目标的日志</summary>
    private bool HoldLogged;

    [Header("Internal UI")]
    internal Image UIActivation;

    [Header("UI Showing")]
    internal Sprite UIInactive;

    [Header("Objects Controller")]
    public GameObject UIShowing;
    private void Start()
    {
        StartMoving = TotalRound;
        CloudUI.gameObject.SetActive(true);StartCoroutine(LoadingInactive());
        UILevel.text = "等级 " + (PlayerPrefs.GetInt("Level") + 1);
        StartCoroutine(MergeHint());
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
            HoldTarget = null;
            MergeDone = false;
            HoldLogged = false;
            Whoosh.Stop();
        }
        if (Input.GetMouseButtonDown(0))
        {
            // 新的一次按压：清掉上一个目标，重新计时
            HoldTarget = null;
            HoldStart = Time.time;
            MergeDone = false;
            HoldLogged = false;
        }
        Vector2 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        // 设置面板打开时不响应操作；按住 Dron（看广告回能量）时不响应，避免顺带丢出一颗子弹
        if (mousePosition.y > -5.883055f
            && FindAnyObjectByType<ComponentnUI>().CheckSettings == false
            && EnergyManager.IsPointerOverEnergy == false)
        {
            if (AccebeltityToTouch && SelectedMode)
            {
                ManagerMouseClickable(); ManagerUI();
                if (PooledObjects != null)
                {
                    // 长按判定放在档位判断之外：这样"档位用完了"也能给出明确提示，
                    // 而不是按住半天毫无反应。
                    UpdateMergePress(mousePosition);
                    if (TotalMover >= CurrentFactor && CurrentFactor > 0)
                    {
                        if (StartPooling && TotalRound >= 1) { StartPoolingObjects(); }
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
        if (max <= 0) max = 130;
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
        BarFilling.fillAmount = (float)((float)TotalRound / (float)StartMoving);
        ValueActive.text = TotalRound + "/" + StartMoving;
    }
    void ManagerMouseClickable()
    {
        if (Input.GetMouseButtonDown(0) && TotalRound > 0)  
        {
            CheckClicked = true;
            StartPooling = true;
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
        // 指针正压在同类型单位上：这一下是要"长按升级"，不要放置。
        // 否则 0.5 秒等待期内可能被 Physics2D.OverlapPoint 抓到地面，在单位头上又叠一个。
        if (HoldTarget != null) return;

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
                        GameObject newSprite = Instantiate(PooledObjects, mousePosition, PooledObjects.transform.rotation);
                        newSprite.transform.SetParent(GameObject.Find(SpawnLocation).transform);
                        RegisterPlaced(newSprite);
                        OldObject = newSprite.transform;
                        TotalRound -= 1 * CurrentFactor;
                        CurrentFactor -= 1;
                        AutorizatedSpawn = false;
                    }
                    if (OldObject == null && SpawnAuto == false)
                    {
                        GameObject newSprite = Instantiate(PooledObjects, mousePosition, PooledObjects.transform.rotation);
                        newSprite.transform.SetParent(GameObject.Find(SpawnLocation).transform);
                        RegisterPlaced(newSprite);
                        OldObject = newSprite.transform;
                        TotalRound -= 1 * CurrentFactor;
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
                        GameObject newSprite = Instantiate(PooledObjects, mousePosition, PooledObjects.transform.rotation);
                        newSprite.transform.SetParent(GameObject.Find(SpawnLocation).transform);
                        RegisterPlaced(newSprite);
                        OldObject = newSprite.transform;
                        TotalRound -= 1 * CurrentFactor;
                        CurrentFactor -= 1;
                        AutorizatedSpawn = false;
                    }
                    if (OldObject == null && SpawnAuto == false)
                    {
                        GameObject newSprite = Instantiate(PooledObjects, mousePosition, PooledObjects.transform.rotation);
                        newSprite.transform.SetParent(GameObject.Find(SpawnLocation).transform);
                        RegisterPlaced(newSprite);
                        OldObject = newSprite.transform;
                        TotalRound -= 1 * CurrentFactor;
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
    IEnumerator LoadingInactive()
    {
        yield return new WaitForSeconds(0.4f);
        CloudUI.SetActive(false);
    }

    // ---------------- 合成守卫 ----------------

    /// <summary>
    /// 开局用顶部那行关卡等级文字闪一下合成规则，几秒后恢复成"等级 N"。
    /// 不新建 UI 元素，避免动到现有布局。
    /// </summary>
    IEnumerator MergeHint()
    {
        if (UILevel == null) yield break;
        string origin = UILevel.text;
        yield return new WaitForSeconds(2f);
        UILevel.text = "长按同类单位升级";
        yield return new WaitForSeconds(4f);
        UILevel.text = origin;
    }

    /// <summary>
    /// 找出指针下可以升级的同类单位。
    /// 先用物理碰撞体命中最稳（不受 pivot 偏移、缩放影响），
    /// 再退回按半径找最近的同类单位。
    /// </summary>
    private MergeUnit FindUnitAt(Vector2 pos)
    {
        Collider2D[] hits = Physics2D.OverlapPointAll(pos);
        MergeUnit best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c == null) continue;
            MergeUnit u = c.GetComponentInParent<MergeUnit>();
            if (u == null) continue;
            if (u.Kind != CurrentKind) continue;
            if (u.Level >= MergeUnit.MaxLevel) continue;
            float d = ((Vector2)u.transform.position - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = u; }
        }
        if (best != null) return best;

        return MergeUnit.FindMergeTarget(pos, MergeRadius, CurrentKind, 0);
    }

    /// <summary>当前选中类型对应的单位 prefab 数组</summary>
    private GameObject[] CurrentKindArray()
    {
        if (AllyManager == null) return null;
        switch (CurrentKind)
        {
            case 0: return AllyManager.ListBarrel;
            case 1: return AllyManager.ListAllyMelee;
            case 2: return AllyManager.ListAllyRange;
        }
        return null;
    }

    /// <summary>
    /// 长按判定：每帧看指针压在哪个同类单位上，同一目标连续压满 MergeHoldTime 才升 1 级。
    ///   - 点一下就松手  → 什么都不发生（避免误触）
    ///   - 按住不放      → 只升 1 级；换目标会重新计时
    ///   - 中途滑开      → HoldTarget 变 null，计时作废
    /// 之所以每帧重新认定而不是在按下那一帧记快照：按下帧的状态很容易被
    /// 输入顺序、UI 点击、协程穿插搞乱，导致"按了没反应"。
    /// </summary>
    private void UpdateMergePress(Vector2 mousePos)
    {
        if (!Input.GetMouseButton(0))
        {
            HoldTarget = null;
            return;
        }

        MergeUnit hover = FindUnitAt(mousePos);
        if (hover == null)
        {
            HoldTarget = null;
            if (!HoldLogged)
            {
                HoldLogged = true;
                Debug.Log($"[合成] 按住中，但半径 {MergeRadius:F2} 内没有 Kind={CurrentKind} 的单位" +
                          $"（场上同类单位 {MergeUnit.CountOf(CurrentKind)} 个）");
            }
            return;
        }

        if (hover != HoldTarget)
        {
            // 换了一个目标：重新计时
            HoldTarget = hover;
            HoldStart = Time.time;
            if (!HoldLogged)
            {
                HoldLogged = true;
                Debug.Log($"[合成] 已按住 {hover.name}（Lv{hover.Level}），保持 {MergeHoldTime:F2}s 后升级");
            }
            return;
        }

        if (MergeDone) return;
        if (Time.time - HoldStart < MergeHoldTime) return;

        MergeDone = true;

        if (TotalMover < CurrentFactor || CurrentFactor <= 0)
        {
            Debug.LogWarning("[合成] 长按到位，但当前单位档位已经用完，需要再点一下单位按钮");
            return;
        }
        if (!AutorizatedSpawn)
        {
            Debug.LogWarning("[合成] 长按到位但这次按压已经放置过单位，松手再按一次");
            return;
        }
        if (TotalRound < 1)
        {
            Debug.LogWarning("[合成] 长按到位但能量不足");
            return;
        }

        if (!TryMergeTarget(hover))
        {
            Debug.LogWarning($"[合成] 升级失败：{hover.name} Lv{hover.Level} → 下一套外观不可用");
        }
    }

    /// <summary>
    /// 把当前选中的放置"喂"到指定的同类单位上：等级 +1、换成下一套外观。
    /// 成功返回 true（已升级并扣能量）。
    /// </summary>
    private bool TryMergeTarget(MergeUnit target)
    {
        if (target == null) return false;

        GameObject[] arr = CurrentKindArray();
        if (arr == null || arr.Length == 0) return false;

        int curIndex = target.Index;

        // 外观沿数组往后走一格，走到底就停在最后一个（数值仍继续成长）
        int nextIndex = Mathf.Min(curIndex + 1, arr.Length - 1);
        GameObject nextPrefab = arr[nextIndex];
        if (nextPrefab == null) return false;

        int newLevel = target.Level + 1;
        if (newLevel > MergeUnit.MaxLevel) return false;

        Vector3 at = target.transform.position;
        Transform parent = target.transform.parent;
        // 用旧单位的朝向，而不是 prefab 资源自带的朝向：
        // UIManager 选中单位时会把 prefab 的 rotation 改成 (-90,0,0)，
        // 若照 prefab 的朝向生成，升上来的新外观会跟原来的摆向不一致。
        Quaternion rot = target.transform.rotation;
        // 左右朝向是靠 localScale.x = -1 做的镜像，新生成的 prefab 默认是 +1，
        // 不继承的话每次升级都会当场翻个身。
        Vector3 scale = target.transform.localScale;

        // 用下一个外观替换旧单位
        Destroy(target.gameObject);
        GameObject upgraded = Instantiate(nextPrefab, at, rot);
        if (parent != null) upgraded.transform.SetParent(parent);
        upgraded.transform.localScale = new Vector3(
            Mathf.Sign(scale.x == 0f ? 1f : scale.x) * Mathf.Abs(nextPrefab.transform.localScale.x),
            Mathf.Abs(nextPrefab.transform.localScale.y),
            Mathf.Abs(nextPrefab.transform.localScale.z));

        MergeUnit unit = upgraded.GetComponent<MergeUnit>();
        if (unit == null) unit = upgraded.AddComponent<MergeUnit>();
        unit.Kind = CurrentKind;
        unit.Index = nextIndex;
        unit.Level = newLevel;
        unit.DamageMul = MergeUnit.DamageFor(newLevel);
        unit.HealthMul = MergeUnit.HealthFor(newLevel);
        unit.ApplyToSelf();
        unit.PlayPop();

        // 与"新放一个单位"同价：升级一次扣当前这一档的能量
        Whoosh.Play();
        TotalRound -= 1 * CurrentFactor;
        CurrentFactor -= 1;
        AutorizatedSpawn = false;
        OldObject = upgraded.transform;

        Debug.Log($"[合成] {unit.Kind} 升到 Lv{newLevel}，伤害×{unit.DamageMul:F2}");
        return true;
    }

    /// <summary>给新放置的单位挂上合成组件（等级 1）</summary>
    internal void RegisterPlaced(GameObject go)
    {
        if (go == null) return;
        MergeUnit unit = go.GetComponent<MergeUnit>();
        if (unit == null) unit = go.AddComponent<MergeUnit>();
        // 索引取自"当前选中的 prefab"在数组里的位置（PooledObjects 就是数组元素）
        GameObject[] arr = CurrentKindArray();
        int idx = arr != null ? System.Array.IndexOf(arr, PooledObjects) : -1;
        unit.Kind = CurrentKind;
        unit.Index = idx < 0 ? 0 : idx;
        unit.Level = 1;
        unit.DamageMul = 1f;
        unit.HealthMul = 1f;
    }

    [Header("Objects Pooling")]
    internal GameObject PooledObjects;

    [Header("Transformer")]
    private Transform OldObject;
}
