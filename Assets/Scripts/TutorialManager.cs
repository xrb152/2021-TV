using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialManager : MonoBehaviour
{
    [Header("Controller Tutorial")]
    public GameObject TutorialOne;
    public GameObject TutorialTwo;
    public GameObject TutorialThree;

    [Header("Controller Drawing")]
    public GameObject DrawingTutorialOne;
    public GameObject DrawingTutorialTwo;
    public GameObject DrawingTutorialThree;


    [Header("GameObjects Secondair")]
    public GameObject[] ListActivateed;

    [Header("合成守卫提示")]
    [Tooltip("提示文案。显示的是复制出来的一份教学卡片，外观与手指动画沿用 DrawingTutorialOne")]
    public string MergeHintText = "长按同类单位可以升级";
    [Tooltip("提示停留秒数（真实时间，不受 timeScale 影响）")]
    public float MergeHintDuration = 3.6f;

    [Header("Boolean Manager")]
    internal bool TutorialOneBool = false;
    internal bool TutorialOneDrawingBool = false;
    internal bool TutorialTwoBol = false;
    internal bool TutorialTwoDrawingBool = false;
    internal bool TutorialThreeBool = false;
    internal bool TutorialThreeDrawingBool = false;

    [Header("Helper Bool")]
    internal bool OneBool = false;
    internal bool TwoBool = false;
    internal bool ThreeBool = false;

    /// <summary>复制出来的「长按升级」提示卡片</summary>
    private GameObject MergeHint;
    private bool MergeHintBuilt = false;
    private bool MergeHintRunning = false;
    /// <summary>新手引导里的那一步已经走完</summary>
    private bool MergeHintDone = false;
    /// <summary>老玩家（引导已经做过）的一次性提示已经触发过</summary>
    private bool MergeHintShownOnce = false;

    private void Update()
    {
        if(PlayerPrefs.GetString("FirstTutorialShow") == "")
        {
            CheckMouseUpAgain();
            if (TutorialOneBool == false)
            {
                Time.timeScale = 0.3f;
                TutorialOne.SetActive(true);
            }
            else
            {
                TutorialOne.SetActive(false);
                if (Input.GetMouseButtonDown(0))
                {
                    OneBool = true;
                }
                if(OneBool && Input.GetMouseButtonUp(0))
                {
                    TutorialOneDrawingBool = true;
                }
                if(TutorialOneDrawingBool == false)
                {
                    DrawingTutorialOne.SetActive(true);
                }
                else
                {
                    DrawingTutorialOne.SetActive(false);
                    if(TutorialTwoBol == false)
                    {
                        TutorialTwo.SetActive(true);
                    }
                    else
                    {
                        TutorialTwo.SetActive(false);
                        if (Input.GetMouseButtonDown(0))
                        {
                            TwoBool = true;
                        }
                        if(TwoBool && Input.GetMouseButtonUp(0))
                        {
                            TutorialTwoDrawingBool = true;
                        }
                        if(TutorialTwoDrawingBool == false)
                        {
                            DrawingTutorialTwo.SetActive(true);
                        }
                        else
                        {
                            DrawingTutorialTwo.SetActive(false);
                            if(TutorialThreeBool == false)
                            {
                                TutorialThree.SetActive(true);
                            }
                            else
                            {
                                TutorialThree.SetActive(false);
                                if (Input.GetMouseButtonDown(0))
                                {
                                    ThreeBool = true;
                                }
                                if(ThreeBool && Input.GetMouseButtonUp(0))
                                {
                                    TutorialThreeDrawingBool = true;
                                }
                                if(TutorialThreeDrawingBool == false)
                                {
                                    DrawingTutorialThree.SetActive(true);
                                }
                                else
                                {
                                    DrawingTutorialThree.SetActive(false);

                                    // 第四步：告诉玩家新玩法 —— 长按同类单位可以升级。
                                    // 不再新建美术资源，直接复制一份教学卡片，只换文案。
                                    if (MergeHintDone)
                                    {
                                        Time.timeScale = 1f;
                                        PlayerPrefs.SetString("FirstTutorialShow", "Done");
                                    }
                                    else if (!MergeHintRunning)
                                    {
                                        StartCoroutine(ShowMergeHint(true));
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        else
        {
            foreach(GameObject Obj in ListActivateed)
            {
                if (Obj != null) Obj.SetActive(true);
            }

            // 引导已经做过的老玩家：新机制只提示一次，避免每关都弹。
            if (!MergeHintShownOnce && !MergeHintRunning && PlayerPrefs.GetInt("MergeHintShown", 0) == 0)
            {
                MergeHintShownOnce = true;
                PlayerPrefs.SetInt("MergeHintShown", 1);
                StartCoroutine(ShowMergeHint(false));
            }
        }
    }

    void CheckMouseUpAgain()
    {

    }

    public void ClickOne()
    {
        TutorialOneBool = true;
    }
    public void ClickTwo()
    {
        TutorialTwoBol = true;
    }
    public void ClickThree()
    {
        TutorialThreeBool = true;
    }

    // ---------------- 长按升级提示 ----------------

    /// <summary>
    /// 现场复制一份「拖动放置」的教学卡片当作长按提示：
    /// 压暗背景、点住底部单位按钮的方框、手指图标、文字位置全都是现成的，
    /// 只把文字换成「长按同类单位可以升级」，这样不用新做资源也不会跑版。
    /// </summary>
    private void EnsureMergeHint()
    {
        if (MergeHintBuilt) return;
        MergeHintBuilt = true;

        GameObject template = DrawingTutorialOne != null ? DrawingTutorialOne : DrawingTutorialTwo;
        if (template == null) return;

        try
        {
            MergeHint = Instantiate(template, template.transform.parent);
            MergeHint.name = "TutorialMergeHint";

            TMP_Text label = MergeHint.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = MergeHintText;
                label.enableWordWrapping = true;
            }

            // 这张卡片只讲解、不拦操作：把射线段全关掉，
            // 免得弹出来的 3 秒里玩家点不了屏幕（老玩家提示尤其明显）。
            foreach (Graphic g in MergeHint.GetComponentsInChildren<Graphic>(true))
            {
                g.raycastTarget = false;
            }

            MergeHint.SetActive(false);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[引导] 生成长按升级提示失败：{e.Message}");
        }
    }

    private IEnumerator ShowMergeHint(bool isTutorialStep)
    {
        MergeHintRunning = true;

        EnsureMergeHint();
        if (MergeHint != null) MergeHint.SetActive(true);

        // 新手引导期间 timeScale 是 0.3，必须用真实时间，否则这一步会拖到十秒以上
        yield return new WaitForSecondsRealtime(MergeHintDuration);

        if (MergeHint != null) MergeHint.SetActive(false);

        MergeHintRunning = false;
        if (isTutorialStep) MergeHintDone = true;
    }
}
