using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine;
using TMPro;

public class LobbyManager : MonoBehaviour
{
    [Header("Controller Manager")]
    public UiLobbyManager ManagerLobby;
    public UiMainLobby MainLobby;

    [Header("Ui Controller")]
    public TextMeshProUGUI UILevel;

    [Header("Text UI")]
    public TextMeshProUGUI Coins;
    public TextMeshProUGUI Gems;

    [Header("UiM")]
    public GameObject[] UIM;

    [Header("货币栏")]
    [Tooltip("金币/宝石目前没有任何消耗点（没有商店、没有内购），先隐藏，免得玩家盯着两个用不掉的数字。将来接上商店后反选这个开关即可恢复。")]
    public bool hideCurrencyBars = true;

    /// <summary>本轮已经开始隐藏货币栏，Update 里就不再往隐藏的文本上写值</summary>
    private bool currencyHidden;

    private void Start()
    {
        UILevel.text = "等级 " + (PlayerPrefs.GetInt("Level") + 1);
        ApplyCurrencyVisibility();
    }
    private void Update()
    {
        // 货币栏被隐藏时不用每帧拼字符串，省一次 GC
        if (currencyHidden) return;

        Coins.text = PlayerPrefs.GetInt("Coins") + "";
        Gems.text = PlayerPrefs.GetInt("Gems") + "";
    }

    /// <summary>
    /// 原来这段在 Update 里每帧执行：等级超过 2 就把 UIM（UiCoin、UiGem 两个货币栏）强制打开。
    /// 现在只执行一次，按 hideCurrencyBars 决定打开还是关闭。
    /// </summary>
    private void ApplyCurrencyVisibility()
    {
        if (UIM == null || UIM.Length == 0) return;

        if (hideCurrencyBars)
        {
            foreach (GameObject MM in UIM)
            {
                if (MM != null) MM.SetActive(false);
            }
            currencyHidden = true;
        }
        else if (PlayerPrefs.GetInt("Level") > 2)
        {
            foreach (GameObject MM in UIM)
            {
                if (MM != null) MM.SetActive(true);
            }
        }
    }
    public void StartGame()
    {
        UIController ControllerUI = FindAnyObjectByType<UIController>();
        PlayerPrefs.SetString("FirstLaunchHome", "Done");
        StartCoroutine(LoadingGame());
        ControllerUI.SetActivateCloud();
    }
    ///////////
    IEnumerator LoadingGame()
    {
        yield return new WaitForSeconds(2f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }
}
