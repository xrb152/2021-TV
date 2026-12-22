using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 穿越戈壁沙丘的核心玩法控制器：沙暴循环。
///
/// 平静备战 → 沙暴预警（3 秒）→ 沙暴（8~12 秒）→ 平静，循环往复：
/// - 沙暴中远程单位伤害减半（风沙遮蔽视线），近战与路障不受影响；
/// - 沙暴中敌人移速 ×1.35（顺风推进）；
/// - 沙暴中击杀回能翻倍（3 → 6，风险换收益）；
/// - 沙暴结束发放一次绿洲补给（+5 能量）。
/// 底部显示距离下一场沙暴的倒计时，沙暴时全屏铺沙尘遮罩与飞沙。
/// </summary>
public class DesertGame : MonoBehaviour
{
    public static DesertGame Instance { get; private set; }

    public const float WarningDuration = 3f;
    public const float StormRangedMultiplier = 0.5f;
    public const float StormEnemySpeedMultiplier = 1.35f;
    public const int BaseKillEnergy = 3;
    public const int StormKillEnergy = 6;
    public const int StormEndBonusEnergy = 5;

    public static readonly Color SandGold = new Color(1f, 0.78f, 0.35f);
    public static readonly Color SandAmber = new Color(0.95f, 0.62f, 0.28f);
    public static readonly Color BulletColor = new Color(1f, 0.86f, 0.45f);
    private static readonly Color StormTint = new Color(0.86f, 0.62f, 0.34f);

    private enum Phase { Calm, Warning, Storm }

    private Phase phase = Phase.Calm;
    private float phaseTimer;
    private float calmDuration = 16f;
    private float stormDuration = 9f;

    // HUD
    private RectTransform gaugeRect;
    private RectTransform gaugeFillRect;
    private Image gaugeFill;
    private TextMeshProUGUI gaugeLabel;
    private TextMeshProUGUI statusText;
    private Image stormOverlay;
    private Transform streakRoot;
    private RectTransform[] streaks;
    private Image[] streakImages;
    private float[] streakSpeeds;
    private readonly Vector2 streakDir = new Vector2(-0.952f, -0.305f);
    private float visualAlpha;
    private float statusOverrideUntil;

    private const float StatusHold = 2.2f;
    private static Sprite whiteSprite;

    public bool IsStorm { get { return phase == Phase.Storm; } }
    public bool IsWarning { get { return phase == Phase.Warning; } }

    /// <summary>沙暴中远程单位伤害减半，其余时间全额。</summary>
    public float RangedDamageMultiplier
    {
        get { return phase == Phase.Storm ? StormRangedMultiplier : 1f; }
    }

    /// <summary>沙暴中敌人顺风加速。</summary>
    public float EnemySpeedMultiplier
    {
        get { return phase == Phase.Storm ? StormEnemySpeedMultiplier : 1f; }
    }

    /// <summary>击杀回能：平静 3、沙暴 6。</summary>
    public int KillEnergyReward
    {
        get { return phase == Phase.Storm ? StormKillEnergy : BaseKillEnergy; }
    }

    /// <summary>指针是否压在底部沙暴倒计时条上（避免误放置）。</summary>
    public bool PointerOnHud
    {
        get
        {
            if (gaugeRect == null) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(gaugeRect, Input.mousePosition, null);
        }
    }

    /// <summary>取当前实例；关卡里没有就现建一个（场景加载顺序不保证，这里兜底）。</summary>
    public static DesertGame Ensure()
    {
        if (Instance != null) return Instance;

        DesertGame existing = FindAnyObjectByType<DesertGame>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        GameObject host = new GameObject("DesertGame");
        return host.AddComponent<DesertGame>();
    }

    /// <summary>运行时生成的纯白小方块，统一给进度条、遮罩、飞沙使用。</summary>
    public static Sprite WhiteSprite
    {
        get
        {
            if (whiteSprite == null)
            {
                const int size = 4;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                texture.SetPixels(pixels);
                texture.Apply();
                texture.filterMode = FilterMode.Bilinear;
                whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                    new Vector2(0.5f, 0.5f), size);
            }
            return whiteSprite;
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
        // 关卡越往后，平静期越短、沙暴越久，压力逐步上来
        calmDuration = Mathf.Clamp(16f - level * 0.4f, 10f, 16f);
        stormDuration = Mathf.Clamp(8f + level * 0.3f, 8f, 12f);

        phase = Phase.Calm;
        phaseTimer = calmDuration + 4f;   // 开局多给 4 秒布防

        BuildHud();
        RefreshStatus();
    }

    private void Update()
    {
        phaseTimer -= Time.deltaTime;
        if (phaseTimer <= 0f)
        {
            if (phase == Phase.Calm) EnterWarning();
            else if (phase == Phase.Warning) EnterStorm();
            else EnterCalm();
        }

        UpdateHud();
        UpdateStormVisuals();

        if (statusOverrideUntil > 0f && Time.unscaledTime > statusOverrideUntil)
        {
            RefreshStatus();
        }
    }

    private void EnterWarning()
    {
        phase = Phase.Warning;
        phaseTimer = WarningDuration;
        RefreshStatus();
        ShowHint("沙暴将至！远程单位即将减半，击杀回能翻倍");
    }

    private void EnterStorm()
    {
        phase = Phase.Storm;
        phaseTimer = stormDuration;
        RefreshStatus();
        ShowHint("沙暴来袭！远程伤害 ×" + StormRangedMultiplier.ToString("0.0") + " · 击杀回能 ×2");
    }

    private void EnterCalm()
    {
        phase = Phase.Calm;
        phaseTimer = calmDuration;

        LevelManager level = FindAnyObjectByType<LevelManager>();
        if (level != null && level.TotalRound < level.EnergyCap)
        {
            level.TotalRound = Mathf.Min(level.EnergyCap, level.TotalRound + StormEndBonusEnergy);
            level.RefreshHUD();
        }

        RefreshStatus();
        ShowHint("沙暴过去 · 绿洲补给 +" + StormEndBonusEnergy);
    }

    /// <summary>供外部（放置提示、升级结果）弹一条短提示。</summary>
    public void ShowHint(string text)
    {
        if (statusText == null) return;
        statusOverrideUntil = Time.unscaledTime + StatusHold;
        statusText.text = text;
    }

    private string DefaultStatus()
    {
        if (phase == Phase.Storm)
        {
            return "沙暴中 · 远程 ×" + StormRangedMultiplier.ToString("0.0") + " · 击杀回能 ×2";
        }
        if (phase == Phase.Warning)
        {
            return "沙暴将至 · 远程即将减半";
        }
        return "备战下一场沙暴 · 长按单位可升级";
    }

    private void RefreshStatus()
    {
        if (statusText == null) return;
        statusOverrideUntil = 0f;
        statusText.text = DefaultStatus();
    }

    private void UpdateHud()
    {
        if (gaugeLabel == null) return;

        if (phase == Phase.Storm)
        {
            gaugeLabel.text = "沙暴中 " + Mathf.CeilToInt(Mathf.Max(0f, phaseTimer)) + "s · 远程伤害减半";
            gaugeLabel.color = new Color(1f, 0.95f, 0.85f, 0.96f);
            SetGauge(phaseTimer / Mathf.Max(0.01f, stormDuration), new Color(0.92f, 0.50f, 0.24f, 1f));
        }
        else if (phase == Phase.Warning)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f);
            gaugeLabel.text = "沙暴将至 " + Mathf.CeilToInt(Mathf.Max(0f, phaseTimer)) + "s！";
            gaugeLabel.color = Color.Lerp(new Color(1f, 0.95f, 0.85f), new Color(1f, 0.55f, 0.25f), pulse);
            SetGauge(1f, new Color(1f, 0.48f, 0.2f, Mathf.Lerp(0.55f, 1f, pulse)));
        }
        else
        {
            gaugeLabel.text = "下一场沙暴 " + Mathf.CeilToInt(Mathf.Max(0f, phaseTimer)) + "s";
            gaugeLabel.color = new Color(1f, 0.95f, 0.85f, 0.96f);
            SetGauge(1f - phaseTimer / Mathf.Max(0.01f, calmDuration), SandGold);
        }
    }

    private void SetGauge(float ratio, Color color)
    {
        ratio = Mathf.Clamp01(ratio);
        // 手工拉填充宽度，不依赖 Image.Filled，避免不同 Unity 版本下空 sprite 表现不一致
        if (gaugeFillRect != null) gaugeFillRect.sizeDelta = new Vector2(512f * ratio, 16f);
        if (gaugeFill != null) gaugeFill.color = color;
    }

    private void UpdateStormVisuals()
    {
        float target = phase == Phase.Storm ? 1f : 0f;
        visualAlpha = Mathf.MoveTowards(visualAlpha, target, Time.unscaledDeltaTime * 2.5f);

        if (stormOverlay != null)
        {
            float alpha = 0f;
            if (phase == Phase.Storm)
            {
                float flicker = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 7f);
                alpha = 0.17f * visualAlpha * flicker;
            }
            else if (phase == Phase.Warning)
            {
                alpha = 0.05f + 0.03f * Mathf.Sin(Time.unscaledTime * 9f);
            }
            Color c = StormTint;
            c.a = Mathf.Max(0f, alpha);
            stormOverlay.color = c;
        }

        bool showStreaks = visualAlpha > 0.01f;
        if (streakRoot != null && streakRoot.gameObject.activeSelf != showStreaks)
        {
            streakRoot.gameObject.SetActive(showStreaks);
        }
        if (!showStreaks || streaks == null) return;

        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < streaks.Length; i++)
        {
            RectTransform streak = streaks[i];
            if (streak == null) continue;

            Vector2 pos = streak.anchoredPosition;
            pos += streakDir * streakSpeeds[i] * dt;
            if (pos.x < -640f || pos.y < -1040f)
            {
                pos.x = Random.Range(600f, 760f);
                pos.y = Random.Range(-880f, 1000f);
            }
            streak.anchoredPosition = pos;

            if (streakImages[i] != null)
            {
                Color sc = streakImages[i].color;
                sc.a = (0.10f + 0.18f * Mathf.Abs(Mathf.Sin(i * 1.7f + Time.unscaledTime * 3f))) * visualAlpha;
                streakImages[i].color = sc;
            }
        }
    }

    private void BuildHud()
    {
        GameObject canvasGo = new GameObject("DesertHudCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // 全屏沙尘遮罩（最底层，不挡点击）
        GameObject overlayGo = new GameObject("SandstormOverlay", typeof(RectTransform), typeof(Image));
        overlayGo.transform.SetParent(canvasGo.transform, false);
        RectTransform overlayRect = overlayGo.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        stormOverlay = overlayGo.GetComponent<Image>();
        stormOverlay.sprite = WhiteSprite;
        stormOverlay.color = new Color(StormTint.r, StormTint.g, StormTint.b, 0f);
        stormOverlay.raycastTarget = false;

        // 飞沙：细长条从右上吹向左下，沙暴时出现
        GameObject streaksGo = new GameObject("SandStreaks", typeof(RectTransform));
        streaksGo.transform.SetParent(canvasGo.transform, false);
        RectTransform streakHost = streaksGo.GetComponent<RectTransform>();
        streakHost.anchorMin = new Vector2(0.5f, 0.5f);
        streakHost.anchorMax = new Vector2(0.5f, 0.5f);
        streakHost.sizeDelta = new Vector2(0f, 0f);
        streakRoot = streaksGo.transform;

        const int streakCount = 18;
        streaks = new RectTransform[streakCount];
        streakImages = new Image[streakCount];
        streakSpeeds = new float[streakCount];
        float angle = Mathf.Atan2(streakDir.y, streakDir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < streakCount; i++)
        {
            GameObject s = new GameObject("SandStreak_" + i, typeof(RectTransform), typeof(Image));
            s.transform.SetParent(streakRoot, false);
            RectTransform sr = s.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0.5f, 0.5f);
            sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.pivot = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(Random.Range(70f, 190f), Random.Range(2.5f, 5.5f));
            sr.anchoredPosition = new Vector2(Random.Range(-560f, 620f), Random.Range(-900f, 980f));
            sr.localRotation = Quaternion.Euler(0f, 0f, angle + Random.Range(-4f, 4f));

            Image img = s.GetComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = new Color(1f, 0.93f, 0.78f, 0f);
            img.raycastTarget = false;

            streaks[i] = sr;
            streakImages[i] = img;
            streakSpeeds[i] = Random.Range(600f, 1300f);
        }
        streaksGo.SetActive(false);

        // 底部沙暴倒计时条（替代原来的四色轮盘）
        GameObject gaugeGo = new GameObject("SandstormGauge", typeof(RectTransform), typeof(Image));
        gaugeGo.transform.SetParent(canvasGo.transform, false);
        gaugeRect = gaugeGo.GetComponent<RectTransform>();
        gaugeRect.anchorMin = new Vector2(0.5f, 0f);
        gaugeRect.anchorMax = new Vector2(0.5f, 0f);
        gaugeRect.pivot = new Vector2(0.5f, 0f);
        gaugeRect.anchoredPosition = new Vector2(0f, 34f);
        gaugeRect.sizeDelta = new Vector2(560f, 108f);
        Image gaugeBg = gaugeGo.GetComponent<Image>();
        gaugeBg.sprite = WhiteSprite;
        gaugeBg.color = new Color(0.13f, 0.09f, 0.06f, 0.62f);
        gaugeBg.raycastTarget = false;

        // 字体沿用场景里的中文字体资产，避免方块字
        TMP_FontAsset font = null;
        LevelManager level = FindAnyObjectByType<LevelManager>();
        if (level != null && level.ValueActive != null) font = level.ValueActive.font;
        if (font == null) font = TMP_Settings.defaultFontAsset;

        GameObject labelGo = new GameObject("GaugeLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(gaugeGo.transform, false);
        RectTransform labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.5f, 1f);
        labelRect.anchorMax = new Vector2(0.5f, 1f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -10f);
        labelRect.sizeDelta = new Vector2(540f, 46f);
        gaugeLabel = labelGo.GetComponent<TextMeshProUGUI>();
        gaugeLabel.font = font;
        gaugeLabel.fontSize = 30f;
        gaugeLabel.alignment = TextAlignmentOptions.Center;
        gaugeLabel.color = new Color(1f, 0.95f, 0.85f, 0.96f);
        gaugeLabel.raycastTarget = false;
        gaugeLabel.text = "下一场沙暴";

        GameObject barBgGo = new GameObject("GaugeBarBg", typeof(RectTransform), typeof(Image));
        barBgGo.transform.SetParent(gaugeGo.transform, false);
        RectTransform barBgRect = barBgGo.GetComponent<RectTransform>();
        barBgRect.anchorMin = new Vector2(0.5f, 0f);
        barBgRect.anchorMax = new Vector2(0.5f, 0f);
        barBgRect.pivot = new Vector2(0.5f, 0f);
        barBgRect.anchoredPosition = new Vector2(0f, 14f);
        barBgRect.sizeDelta = new Vector2(516f, 20f);
        Image barBg = barBgGo.GetComponent<Image>();
        barBg.sprite = WhiteSprite;
        barBg.color = new Color(0.25f, 0.18f, 0.12f, 0.9f);
        barBg.raycastTarget = false;

        GameObject fillGo = new GameObject("GaugeBarFill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(barBgGo.transform, false);
        gaugeFillRect = fillGo.GetComponent<RectTransform>();
        gaugeFillRect.anchorMin = new Vector2(0f, 0f);
        gaugeFillRect.anchorMax = new Vector2(0f, 0f);
        gaugeFillRect.pivot = new Vector2(0f, 0f);
        gaugeFillRect.anchoredPosition = new Vector2(2f, 2f);
        gaugeFillRect.sizeDelta = new Vector2(0f, 16f);
        gaugeFill = fillGo.GetComponent<Image>();
        gaugeFill.sprite = WhiteSprite;
        gaugeFill.color = SandGold;
        gaugeFill.raycastTarget = false;

        // 状态文字：沿用原来顶部提示位
        GameObject statusGo = new GameObject("DesertStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusGo.transform.SetParent(canvasGo.transform, false);
        RectTransform statusRect = statusGo.GetComponent<RectTransform>();
        statusRect.anchorMin = new Vector2(0.5f, 0.80f);
        statusRect.anchorMax = new Vector2(0.5f, 0.80f);
        statusRect.pivot = new Vector2(0.5f, 0.5f);
        statusRect.anchoredPosition = Vector2.zero;
        statusRect.sizeDelta = new Vector2(1040f, 90f);
        statusText = statusGo.GetComponent<TextMeshProUGUI>();
        statusText.font = font;
        statusText.fontSize = 40f;
        statusText.alignment = TextAlignmentOptions.Center;
        statusText.color = new Color(1f, 1f, 1f, 0.96f);
        statusText.raycastTarget = false;
    }
}
