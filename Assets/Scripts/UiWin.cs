using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine;
using TMPro;

/// <summary>
/// 胜利结算面板（转盘选奖励）。
///
/// 原实现两个按钮都只写 PlayerPrefs，其中「免费领取」既不关面板也不切场景，
/// 转盘还被停掉，点完之后整个界面就定在那里 —— 表现就是"卡死"。
/// 现在统一走 Settle()：发奖 → 锁面板 → 云层动画 → 回大厅。
/// </summary>
public class UiWin : MonoBehaviour
{
    [Header("GameObjects")]
    public GameObject CloudUI;

    [Header("Transformer")]
    public Transform PointRotation;
    public Transform circleCenter;

    [Header("floating Controller")]
    internal float SpeedRotation = 200;
    internal float[] values = new float[] { 45f, 90f, 135f, 180f, 225f, 270f, 315f, 360f }; // Array of values for each division

    [Header("Integer Controller")]
    private int currentIndex = 0; // Current index in the values array
    private int Coins = 24;
    private int Gems = 1;

    [Header("UI Shower")]
    public TextMeshProUGUI RewaredUICoins;
    public TextMeshProUGUI RewaredUIGems;

    [Header("Button Rewared")]
    public TextMeshProUGUI CoinsUI;
    public TextMeshProUGUI GemsUI;

    [Header("Boolean Manager")]
    internal bool LoadingCircle = true;

    /// <summary>正在等激励视频回包，用来挡住连点</summary>
    private bool requesting = false;
    /// <summary>已经发过奖并开始切场景，任何按钮都不再有反应</summary>
    private bool settled = false;

    /// <summary>转盘当前档位倍数，最低 1 倍，避免指针停在 0 格时领到 0</summary>
    private int Multiplier
    {
        get { return Mathf.Max(1, currentIndex); }
    }

    private void Start()
    {
        RewaredUICoins.text = Coins + "";
        RewaredUIGems.text = Gems + "";
    }

    private void Update()
    {
        if (LoadingCircle)
        {
            float horizontalInput = 1;

            // Calculate the rotation amount based on the input and rotation speed
            float rotationAmount = -horizontalInput * SpeedRotation * Time.deltaTime;

            // Rotate the arrow around the circle center
            PointRotation.RotateAround(circleCenter.position, Vector3.forward, rotationAmount);

            // Check if the arrow has crossed a division boundary
            if (rotationAmount < 0 && PointRotation.rotation.eulerAngles.z <= values[currentIndex])
            {
                // Increment the current index
                currentIndex = (currentIndex + 1) % values.Length;
            }
            else if (rotationAmount > 0 && PointRotation.rotation.eulerAngles.z >= values[currentIndex])
            {
                // Decrement the current index
                currentIndex = (currentIndex - 1 + values.Length) % values.Length;
            }
            CoinsUI.text = Coins * Multiplier + "";
            GemsUI.text = Gems * Multiplier + "";
        }
    }

    /// <summary>
    /// 「免费领取」：看激励视频拿当前档位倍数，看完/失败都往下走，不会停在面板上。
    /// </summary>
    public void ClaimReward()
    {
        if (settled || requesting) return;
        requesting = true;
        LoadingCircle = false;

        int mul = Multiplier;

#if UNITY_EDITOR
        // 编辑器里没有真实广告，直接按最高档发放，方便调试
        Settle(mul);
#else
        AdManager ad = AdManager.Instance;
        if (ad == null)
        {
            Debug.LogWarning("[结算] 场景里没有 AdManager，直接发放奖励");
            Settle(mul);
            return;
        }

        Debug.Log($"[结算] 请求激励视频，领取 {Coins * mul} 金币 / {Gems * mul} 宝石");
        ad.ShowRewardedVideoAd(
            () => Settle(mul),
            err =>
            {
                // 广告失败也要把玩家放走，否则又回到"卡在面板上"
                Debug.LogWarning($"[结算] 激励视频失败：{err}，按 1 倍发放");
                Settle(1);
            });
#endif
    }

    /// <summary>
    /// 「不用了」：拿 1 倍奖励直接走。广告还在回包时点它也不算卡死，会放弃等待。
    /// </summary>
    public void Nothanks()
    {
        if (settled) return;
        Settle(1);
    }

    /// <summary>
    /// 唯一的收尾口：发奖 → 锁定面板 → 云层动画 → 回大厅。
    /// 关卡等级由 LevelManager.Finish() 负责 +1，这里不能再加，否则一次胜利跳两级。
    /// </summary>
    private void Settle(int multiplier)
    {
        if (settled) return;
        settled = true;
        requesting = false;
        LoadingCircle = false;

        int mul = Mathf.Max(1, multiplier);
        int coinGain = Coins * mul;
        int gemGain = Gems * mul;

        PlayerPrefs.SetInt("Coins", PlayerPrefs.GetInt("Coins") + coinGain);
        PlayerPrefs.SetInt("Gems", PlayerPrefs.GetInt("Gems") + gemGain);
        PlayerPrefs.Save();

        // 让按钮上的数字停在"实际到手"的数上，避免玩家以为自己领了 0
        if (CoinsUI != null) CoinsUI.text = coinGain + "";
        if (GemsUI != null) GemsUI.text = gemGain + "";

        Debug.Log($"[结算] 领取 x{mul}：金币 +{coinGain}，宝石 +{gemGain}");

        StartCoroutine(LoadingNextScene());
    }

    IEnumerator LoadingNextScene()
    {
        if (CloudUI != null)
        {
            CloudUI.SetActive(true);
            Animator anim = CloudUI.GetComponent<Animator>();
            if (anim != null) anim.Play("CloudPos 0");
        }
        yield return new WaitForSeconds(1.5f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex - 1);
    }
}
