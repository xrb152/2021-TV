using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 彩虹小径闯关的核心玩法控制器：四色轮转。
///
/// 与原版「无尽防守 / 拖放堆塔」的区别：
/// - 敌人分四色，头顶有同色血条；
/// - 玩家切换当前色，同色火力高伤、异色仍能打（0.85 倍）；
/// - 连续同色击杀攒连击，满 5 连触发全屏彩虹波（全场伤害 + 回能）。
///
/// 颜色从 7 色收到 4 色：7 色时红橙黄在 100px 色块上分不清，
/// 且一屏能同时出现五种颜色，玩家被迫同时喂多个方向，玩起来很累。
/// 现在是色相均匀分布的四色（红 355° / 黄 45° / 绿 145° / 蓝 212°），拇指也不用横扫。
/// 七彩仍用于加载页等纯装饰场景（见 Spectrum）。
/// </summary>
public class RainbowGame : MonoBehaviour
{
    public static RainbowGame Instance { get; private set; }

    /// <summary>玩法用色数上限。轮盘、敌人配色、单位定格色都只在这个范围内。</summary>
    public const int MaxColors = 4;

    /// <summary>玩法四色，色相均匀分布，任意两色都不会在小色块上糊在一起。</summary>
    public static readonly Color[] Palette = new Color[]
    {
        new Color(1.00f, 0.29f, 0.32f), // 红
        new Color(1.00f, 0.80f, 0.22f), // 黄
        new Color(0.25f, 0.85f, 0.48f), // 绿
        new Color(0.27f, 0.55f, 1.00f)  // 蓝
    };

    public static readonly string[] PaletteNames = new string[]
    {
        "红", "黄", "绿", "蓝"
    };

    /// <summary>七色彩虹，只给加载页、闪光等纯视觉场合用，不参与颜色匹配。</summary>
    public static readonly Color[] Spectrum = new Color[]
    {
        new Color(1.00f, 0.30f, 0.30f), // 红
        new Color(1.00f, 0.60f, 0.18f), // 橙
        new Color(1.00f, 0.90f, 0.25f), // 黄
        new Color(0.30f, 0.86f, 0.42f), // 绿
        new Color(0.22f, 0.68f, 1.00f), // 蓝
        new Color(0.48f, 0.40f, 0.98f), // 靛
        new Color(0.94f, 0.42f, 0.86f)  // 紫
    };

    internal int CurrentColorIndex = 0;
    internal int PaletteSize = MaxColors;
    internal int Chain = 0;
    internal int BestChain = 0;

    private const int ChainForWave = 5;
    private const float WaveDamage = 25f;
    private const int WaveEnergy = 8;
    private const float StatusHold = 1.6f;

    private Image[] colorButtons;
    private Outline[] colorOutlines;
    private Image[] chainDots;
    private TextMeshProUGUI statusText;
    private Image flashImage;
    private TMP_FontAsset statusFont;

    private bool wheelPointerDown = false;
    private int wheelReleaseFrame = -1;
    private float statusOverrideUntil = 0f;
    private static Sprite dotSprite;

    /// <summary>取当前实例；关卡里没有就现建一个（场景加载顺序不保证，这里兜底）。</summary>
    public static RainbowGame Ensure()
    {
        if (Instance != null) return Instance;

        RainbowGame existing = FindAnyObjectByType<RainbowGame>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        GameObject host = new GameObject("RainbowGame");
        return host.AddComponent<RainbowGame>();
    }

    public static Color CurrentColor
    {
        get
        {
            if (Instance == null) return Palette[0];
            return Palette[Instance.CurrentColorIndex];
        }
    }

    /// <summary>敌人头顶色珠使用的圆形贴图，全局只生成一次。</summary>
    public static Sprite DotSprite
    {
        get
        {
            if (dotSprite == null) dotSprite = CreateDotSprite();
            return dotSprite;
        }
    }

    /// <summary>轮盘按下后短时间内屏蔽场景放置，防止误触。</summary>
    internal bool PointerOnWheel
    {
        get { return wheelPointerDown || Time.frameCount <= wheelReleaseFrame; }
    }

    internal void SetWheelPointer(bool down)
    {
        if (down)
        {
            wheelPointerDown = true;
            wheelReleaseFrame = -1;
        }
        else
        {
            wheelPointerDown = false;
            wheelReleaseFrame = Time.frameCount + 1;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        int level = PlayerPrefs.GetInt("Level", 0);
        // 每两关多一种颜色：0~1 关 2 色，2~3 关 3 色，4 关以后 4 色。
        // 比原来「每关加一色、两关到 4 色」节奏更缓，玩家有时间把一种颜色用熟。
        PaletteSize = Mathf.Clamp(2 + level / 2, 2, MaxColors);
        CurrentColorIndex = 0;
        Chain = 0;
        BestChain = 0;

        BuildWheel();
        RefreshStatus();
    }

    private void Update()
    {
        // 键盘 1~4 也能切色，方便编辑器里调试
        for (int i = 0; i < MaxColors; i++)
        {
            KeyCode key = (KeyCode)((int)KeyCode.Alpha1 + i);
            if (Input.GetKeyDown(key)) SelectColor(i);
        }

        if (statusOverrideUntil > 0f && Time.unscaledTime > statusOverrideUntil)
        {
            statusOverrideUntil = 0f;
            RefreshStatus();
        }
    }

    public void SelectColor(int index)
    {
        if (index < 0 || index >= PaletteSize || index >= Palette.Length) return;
        if (index == CurrentColorIndex) return;

        CurrentColorIndex = index;
        RefreshButtonStates();
        RefreshChainDots();
        RefreshStatus();
    }

    /// <summary>同色 / 异色命中的即时反馈，连击只在击杀时累积。</summary>
    internal void RegisterHit(bool sameColor)
    {
        if (sameColor)
        {
            int idx = CurrentColorIndex;
            if (colorButtons != null && idx < colorButtons.Length && colorButtons[idx] != null)
            {
                StartCoroutine(ButtonPulse(colorButtons[idx].transform));
            }
            RefreshStatus(HitSameColorText);
        }
        else
        {
            RefreshStatus(HitWrongColorText);
        }
    }

    // 文案跟 Enemy 的倍率常量走，避免改了数值提示对不上
    private static readonly string HitSameColorText = "同色命中！伤害 ×" + Enemy.SameColorMultiplier.ToString("0.0");
    private static readonly string HitWrongColorText = "异色命中 · 伤害 ×" + Enemy.WrongColorMultiplier.ToString("0.00");

    /// <summary>供外部（放置单位、重涂）弹一条短提示。</summary>
    internal void ShowHint(string text)
    {
        RefreshStatus(text);
    }

    /// <summary>敌人被击败时调用；只有与当前色一致才续连击。</summary>
    internal void RegisterKill(int enemyColorIndex)
    {
        if (enemyColorIndex != CurrentColorIndex) return;

        Chain++;
        if (Chain > BestChain) BestChain = Chain;
        RefreshChainDots();

        if (Chain >= ChainForWave)
        {
            TriggerRainbowWave();
            return;
        }

        RefreshStatus("彩虹连击 ×" + Chain + "　再 " + (ChainForWave - Chain) + " 触发彩虹波");
    }

    private void TriggerRainbowWave()
    {
        Chain = 0;
        RefreshChainDots();

        LevelManager level = FindAnyObjectByType<LevelManager>();
        if (level != null)
        {
            level.TotalRound = Mathf.Min(level.EnergyCap, level.TotalRound + WaveEnergy);
            level.RefreshHUD();
        }

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enermy");
        for (int i = 0; i < enemies.Length; i++)
        {
            Enemy enemy = enemies[i].GetComponent<Enemy>();
            if (enemy != null) enemy.ApplyWaveDamage(WaveDamage);
        }

        if (flashImage != null) StartCoroutine(FlashRoutine());
        RefreshStatus("彩虹波！全场伤害 + 能量 +" + WaveEnergy);
    }

    private IEnumerator FlashRoutine()
    {
        const float duration = 0.6f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Color c = Color.HSVToRGB(t % 1f, 0.65f, 1f);
            c.a = Mathf.Lerp(0.42f, 0f, t);
            if (flashImage != null) flashImage.color = c;
            yield return null;
        }
        if (flashImage != null) flashImage.color = new Color(1f, 1f, 1f, 0f);
    }

    private IEnumerator ButtonPulse(Transform target)
    {
        if (target == null) yield break;
        float elapsed = 0f;
        while (elapsed < 0.18f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / 0.18f);
            float scale = Mathf.Lerp(1.35f, 1.16f, t);
            target.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }
    }

    private void RefreshButtonStates()
    {
        if (colorButtons == null) return;
        for (int i = 0; i < colorButtons.Length; i++)
        {
            bool unlocked = i < PaletteSize;
            bool selected = unlocked && i == CurrentColorIndex;
            if (colorButtons[i] != null)
            {
                colorButtons[i].color = unlocked
                    ? Palette[i]
                    : new Color(0.25f, 0.25f, 0.25f, 0.45f);
                colorButtons[i].transform.localScale = selected
                    ? new Vector3(1.16f, 1.16f, 1f)
                    : Vector3.one;
            }
            if (colorOutlines != null && colorOutlines[i] != null)
            {
                colorOutlines[i].enabled = selected;
            }
        }
    }

    /// <summary>状态文字下方的五连击进度点，直观显示距离彩虹波还差几连。</summary>
    private void RefreshChainDots()
    {
        if (chainDots == null) return;
        for (int i = 0; i < chainDots.Length; i++)
        {
            if (chainDots[i] == null) continue;
            bool lit = i < Chain;
            chainDots[i].color = lit
                ? Palette[CurrentColorIndex]
                : new Color(0.25f, 0.25f, 0.3f, 0.55f);
            float scale = lit ? 1.15f : 0.85f;
            chainDots[i].transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void RefreshStatus(string overrideText = null)
    {
        if (statusText == null) return;

        // 颜色是「放置时定格」的，所以这里写明它只决定新单位，避免玩家以为切了色全场就变
        string normal = "新单位色：" + PaletteNames[CurrentColorIndex]
            + (Chain > 0 ? "　连击 ×" + Chain : "");

        if (string.IsNullOrEmpty(overrideText))
        {
            statusOverrideUntil = 0f;
            statusText.text = normal;
        }
        else
        {
            statusOverrideUntil = Time.unscaledTime + StatusHold;
            statusText.text = overrideText;
        }
    }

    private void BuildWheel()
    {
        // 场景里通常已有 EventSystem（原 UI 按钮需要），这里做兜底防止轮盘点不动
        if (EventSystem.current == null)
        {
            GameObject eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<StandaloneInputModule>();
        }

        GameObject canvasGo = new GameObject("RainbowWheelCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // 全屏彩虹闪光（最底层，不挡点击）
        GameObject flashGo = new GameObject("RainbowFlash", typeof(RectTransform), typeof(Image));
        flashGo.transform.SetParent(canvasGo.transform, false);
        RectTransform flashRect = flashGo.GetComponent<RectTransform>();
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.offsetMin = Vector2.zero;
        flashRect.offsetMax = Vector2.zero;
        flashImage = flashGo.GetComponent<Image>();
        flashImage.color = new Color(1f, 1f, 1f, 0f);
        flashImage.raycastTarget = false;

        // 底部轮盘：4 个色块横排，整体收窄到 536px。
        // 原来 7 个铺了 900px，拇指要横跨整屏才能点到最边上的颜色。
        GameObject bar = new GameObject("ColorWheel", typeof(RectTransform));
        bar.transform.SetParent(canvasGo.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0.5f, 0f);
        barRect.anchorMax = new Vector2(0.5f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.anchoredPosition = new Vector2(0f, 36f);
        barRect.sizeDelta = new Vector2(MaxColors * 124f + 40f, 128f);

        colorButtons = new Image[MaxColors];
        colorOutlines = new Outline[MaxColors];

        for (int i = 0; i < MaxColors; i++)
        {
            int idx = i;
            GameObject buttonGo = new GameObject("Color_" + idx,
                typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(barRect, false);
            RectTransform rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(112f, 112f);
            // 4 个色块按 124 间距排，整体居中
            rect.anchoredPosition = new Vector2((idx - (MaxColors - 1) * 0.5f) * 124f, 0f);

            Image image = buttonGo.GetComponent<Image>();
            image.color = Palette[idx];
            colorButtons[idx] = image;

            Outline outline = buttonGo.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.95f);
            outline.effectDistance = new Vector2(5f, 5f);
            outline.enabled = false;
            colorOutlines[idx] = outline;

            Button button = buttonGo.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(delegate { SelectColor(idx); });

            // 用 Unity 内置 EventTrigger 做按下/抬起屏蔽，
            // 不引入额外脚本文件，避免自定义组件未被导入导致编译失败
            EventTrigger trigger = buttonGo.AddComponent<EventTrigger>();

            EventTrigger.Entry downEntry = new EventTrigger.Entry();
            downEntry.eventID = EventTriggerType.PointerDown;
            downEntry.callback.AddListener(delegate(BaseEventData data) { SetWheelPointer(true); });
            trigger.triggers.Add(downEntry);

            EventTrigger.Entry upEntry = new EventTrigger.Entry();
            upEntry.eventID = EventTriggerType.PointerUp;
            upEntry.callback.AddListener(delegate(BaseEventData data) { SetWheelPointer(false); });
            trigger.triggers.Add(upEntry);
        }

        // 状态文字沿用场景里已有的中文字体资产，避免出现方块字
        LevelManager level = FindAnyObjectByType<LevelManager>();
        if (level != null && level.ValueActive != null) statusFont = level.ValueActive.font;
        if (statusFont == null) statusFont = TMP_Settings.defaultFontAsset;

        GameObject statusGo = new GameObject("RainbowStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusGo.transform.SetParent(canvasGo.transform, false);
        RectTransform statusRect = statusGo.GetComponent<RectTransform>();
        statusRect.anchorMin = new Vector2(0.5f, 0.80f);
        statusRect.anchorMax = new Vector2(0.5f, 0.80f);
        statusRect.pivot = new Vector2(0.5f, 0.5f);
        statusRect.anchoredPosition = Vector2.zero;
        statusRect.sizeDelta = new Vector2(1000f, 90f);
        statusText = statusGo.GetComponent<TextMeshProUGUI>();
        statusText.font = statusFont;
        statusText.fontSize = 42f;
        statusText.alignment = TextAlignmentOptions.Center;
        statusText.color = new Color(1f, 1f, 1f, 0.96f);
        statusText.raycastTarget = false;

        // 五连击进度点，位于状态文字下方
        chainDots = new Image[ChainForWave];
        for (int i = 0; i < ChainForWave; i++)
        {
            GameObject dotGo = new GameObject("ChainDot_" + i,
                typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(canvasGo.transform, false);
            RectTransform dotRect = dotGo.GetComponent<RectTransform>();
            dotRect.anchorMin = new Vector2(0.5f, 0.755f);
            dotRect.anchorMax = new Vector2(0.5f, 0.755f);
            dotRect.sizeDelta = new Vector2(38f, 38f);
            dotRect.anchoredPosition = new Vector2(
                (i - (ChainForWave - 1) * 0.5f) * 52f, 0f);
            Image dot = dotGo.GetComponent<Image>();
            dot.sprite = DotSprite;
            dot.raycastTarget = false;
            chainDots[i] = dot;
        }

        RefreshButtonStates();
        RefreshChainDots();
    }

    private static Sprite CreateDotSprite()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                pixels[y * size + x] = distance <= size * 0.46f
                    ? Color.white
                    : new Color(1f, 1f, 1f, 0f);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Bilinear;
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
