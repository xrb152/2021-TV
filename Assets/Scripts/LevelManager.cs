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
    [Tooltip("按下的位置离单位多近才算按在它身上")]
    public float MergeRadius = 0.55f;
    [Tooltip("按住多久才触发升级。设 0 就是点一下立刻升级")]
    public float MergeHoldTime = 0.5f;
    [Tooltip("当前选中的单位类型：0=路障 1=近战 2=远程，由 UIManager 按钮设置")]
    internal int CurrentKind = 0;

    /// <summary>本次按下的起点，用于区分「按在单位上」和「拖拽铺一排」</summary>
    private Vector2 PressPos;
    private bool HasPressPos = false;
    private float PressDownTime;
    /// <summary>按下瞬间落在哪个同类单位上；null 表示这次按压不是合成按压</summary>
    private MergeUnit PressTarget;
    /// <summary>本次按压是"按在单位上"，期间不做放置，避免在单位头上叠一个</summary>
    private bool MergePress = false;
    /// <summary>本次按压已经合成过，继续按住也不会再升</summary>
    private bool MergeDone = false;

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
            HasPressPos = false;
            PressTarget = null;
            MergePress = false;
            MergeDone = false;
            Whoosh.Stop();
        }
        if (Input.GetMouseButtonDown(0) && mainCamera != null)
        {
            // 记下按下的起点和时刻：只有"按在同单位上 + 按住满 MergeHoldTime"才升级，
            // 快速点一下不会误升；拖拽铺一排也不算。
            PressPos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            HasPressPos = true;
            PressDownTime = Time.time;
            MergeDone = false;
            PressTarget = SelectedMode
                ? MergeUnit.FindMergeTarget(PressPos, MergeRadius, CurrentKind, 0)
                : null;
            MergePress = PressTarget != null;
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
                    if (TotalMover >= CurrentFactor && CurrentFactor > 0)
                    {
                        UpdateMergePress(mousePosition);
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
        // 这次按压是"按在同类单位上"的合成按压：期间不做放置，
        // 否则 0.5 秒等待期内可能被 Physics2D.OverlapPoint 抓到地面，在单位头上又叠一个。
        if (MergePress) return;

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
    /// 长按判定：按住"按下瞬间落在的那个同类单位"满 MergeHoldTime 才升级一次。
    ///   - 快速点一下  → 什么都不发生（避免误触）
    ///   - 一直按住    → 只升 1 级，不会连续升级
    ///   - 按住后滑开  → 作废，交回放置逻辑，当作拖拽铺路
    /// </summary>
    private void UpdateMergePress(Vector2 mousePos)
    {
        if (!HasPressPos || PressTarget == null || MergeDone) return;

        if (Vector2.Distance(PressPos, mousePos) > MergeRadius * 2f)
        {
            PressTarget = null;
            MergePress = false;
            return;
        }

        if (Time.time - PressDownTime < MergeHoldTime) return;

        MergeDone = true;
        if (!AutorizatedSpawn || TotalRound < 1) return;
        TryMergeTarget(PressTarget);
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

        // 用下一个外观替换旧单位
        Destroy(target.gameObject);
        GameObject upgraded = Instantiate(nextPrefab, at, rot);
        if (parent != null) upgraded.transform.SetParent(parent);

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

        Debug.Log($"[合成] {target.Kind} 升到 Lv{newLevel}，伤害×{unit.DamageMul:F2}");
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
