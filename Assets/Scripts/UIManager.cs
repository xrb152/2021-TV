using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    [Header("Manager Controller")]
    public LevelManager ManagerController;
    public PoolAlly AllyManager;

    [Header("UI Shower")]
    public Sprite UIActive;
    public Sprite UIInactive;

    [Header("UI Objects")]
    public Image UILeft;
    public Image UICenter;
    public Image UIRight;

    [Header("Icons")]
    public Image IconLeft;
    public Image IconRight;
    public Image IconCenter;

    // 选中态描边跟随七色轮盘的当前色，让 UI 与新玩法联动
    private Image[] selectionFrames;
    private Outline[] selectionOutlines;

    void Start()
    {
        ReactiveAll();

        selectionFrames = new Image[] { UILeft, UICenter, UIRight };
        selectionOutlines = new Outline[selectionFrames.Length];
        for (int i = 0; i < selectionFrames.Length; i++)
        {
            if (selectionFrames[i] == null) continue;
            Outline outline = selectionFrames[i].GetComponent<Outline>();
            if (outline == null)
            {
                outline = selectionFrames[i].gameObject.AddComponent<Outline>();
            }
            outline.effectDistance = new Vector2(6f, 6f);
            outline.effectColor = RainbowGame.CurrentColor;
            outline.enabled = false;
            selectionOutlines[i] = outline;
        }
    }
    private void Update()
    {
        if(ManagerController.TotalRound < 6)
        {
            UILeft.transform.localScale = new Vector3(1f, 1f, 1f);
            UILeft.sprite = UIInactive;
        }
        if (ManagerController.TotalRound < 13)
        {
            UICenter.transform.localScale = new Vector3(1f, 1f, 1f);
            UICenter.sprite = UIInactive;
        }
        if (ManagerController.TotalRound < 30)
        {
            UIRight.transform.localScale = new Vector3(1f, 1f, 1f);
            UIRight.sprite = UIInactive;
        }

        if (selectionFrames == null || selectionOutlines == null) return;
        for (int i = 0; i < selectionFrames.Length; i++)
        {
            if (selectionFrames[i] == null || selectionOutlines[i] == null) continue;
            bool selected = selectionFrames[i].sprite == UIActive;
            selectionOutlines[i].enabled = selected;
            if (selected)
            {
                selectionOutlines[i].effectColor = RainbowGame.CurrentColor;
            }
        }
    }
    void ReactiveAll()
    {
        UILeft.transform.localScale = new Vector3(1f, 1f, 1f);
        UICenter.transform.localScale = new Vector3(1f, 1f, 1f);
        UIRight.transform.localScale = new Vector3(1f, 1f, 1f);
        ////
        UILeft.sprite = UIInactive;
        UICenter.sprite = UIInactive;
        UIRight.sprite = UIInactive;
    }
    public void ClickLeft()
    {
        ReactiveAll();
        if (CanAfford(6))
        {
            UILeft.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
            UILeft.sprite = UIActive;
            ManagerController.SpawnLocation = "PoolAlly";
            ManagerController.UIActivation = UILeft;
            ManagerController.UIInactive = UIInactive;
            ManagerController.CurrentFactor = 6;
            ManagerController.TotalMover = 6;
            ManagerController.SelectedMode = true;
            ManagerController.AutorizatedSpawn = true;

            /////
            GameObject Object = ManagerController.PooledObjects;
            foreach(GameObject ActiveBarrel in AllyManager.ListBarrel)
            {
                if(IconLeft.sprite.name == ActiveBarrel.name)
                {
                    ActiveBarrel.transform.rotation = Quaternion.Euler(0, 0, 0);
                    ManagerController.PooledObjects = ActiveBarrel;
                    Object = ActiveBarrel;
                }
            }
        }
    }
    public void ClickCenter()
    {
        ReactiveAll();
        if (CanAfford(13))
        {
            UICenter.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
            UICenter.sprite = UIActive;
            ManagerController.SpawnLocation = "PoolAlly";
            ManagerController.UIActivation = UICenter;
            ManagerController.UIInactive = UIInactive;
            ManagerController.CurrentFactor = 13;
            ManagerController.TotalMover = 13;
            ManagerController.SelectedMode = true;
            ManagerController.AutorizatedSpawn = true;

            /////
            GameObject Object = ManagerController.PooledObjects;
            foreach(GameObject ActiveMelee in AllyManager.ListAllyMelee)
            {
                if (IconCenter.sprite.name == ActiveMelee.name)
                {
                    ActiveMelee.transform.rotation = Quaternion.Euler(-90, 0, 0);
                    ManagerController.PooledObjects = ActiveMelee;
                    Object = ActiveMelee;
                }
            }
        }
    }
    public void ClickRight()
    {
        ReactiveAll();
        if (CanAfford(30))
        {
            UIRight.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
            UIRight.sprite = UIActive;
            ManagerController.SpawnLocation = "PoolAlly";
            ManagerController.UIActivation = UIRight;
            ManagerController.UIInactive = UIInactive;
            ManagerController.CurrentFactor = 30;
            ManagerController.TotalMover = 30;
            ManagerController.SelectedMode = true;
            ManagerController.AutorizatedSpawn = true;

            /////
            GameObject Object = ManagerController.PooledObjects;
            foreach(GameObject ActiveRange in AllyManager.ListAllyRange)
            {
                if (IconRight.sprite.name == ActiveRange.name)
                {
                    ActiveRange.transform.rotation = Quaternion.Euler(-90, 0, 0);
                    ManagerController.PooledObjects = ActiveRange;
                    Object = ActiveRange;
                }
            }
        }
    }

    /// <summary>
    /// 能量是否够支付该单位的放置单价（路障 6 / 近战 13 / 远程 30）。
    /// 原版三个按钮统一判 TotalRound > 3，所以 4 点能量也能选中 30 点的远程单位。
    /// 付不起时顺手清掉选中态，避免上一次的选择残留下来还能继续放置。
    /// </summary>
    private bool CanAfford(int cost)
    {
        if (ManagerController == null) return false;

        if (ManagerController.TotalRound < cost)
        {
            ManagerController.SelectedMode = false;
            ManagerController.CurrentFactor = 0;
            ManagerController.TotalMover = 0;
            return false;
        }

        return true;
    }
}
