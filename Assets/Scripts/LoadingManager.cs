using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine;
using TMPro;

public class LoadingManager : MonoBehaviour
{
    [Header("UI Controller")]
    public Image FillingBar;
    public Slider SliderBar;

    [Header("Animator Controller")]
    public Animator ControllerAnimation;

    [Header("Floating Manager")]
    public float TimeToNextLoad = 0f;

    [Header("Scripts Controller")]
    public ScriptableObject[] ListObjects;

    [Header("Boolean Manager")]
    internal bool CheckLoaded = true;

    private void Start()
    {
        ApplyDesertTheme();
        ManagerAds();
        if (SliderBar != null) SliderBar.gameObject.SetActive(true);

        // 防止 TimeToNextLoad 为 0 或负数导致除以 0（fillAmount 变 Infinity，进度条永远卡住）
        if (TimeToNextLoad <= 0f)
        {
            Debug.LogWarning("[Loading] TimeToNextLoad 未配置或<=0，使用默认值 5 秒");
            TimeToNextLoad = 5f;
        }

        if (FillingBar != null) FillingBar.fillAmount = 0f;
        if (SliderBar != null) SliderBar.value = 0f;
    }
    /// <summary>
    /// 穿越戈壁沙丘的加载界面主题化。
    /// 不新增图片资源：戈壁暮色背景（落日、沙丘、沙纹）运行时生成，
    /// 替换场景里那批 2000×2000 的大图层；再加沙金色带顶栏与标题。
    /// </summary>
    private void ApplyDesertTheme()
    {
        Sprite background = CreateDesertBackground();

        Image[] images = FindObjectsOfType<Image>();
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            RectTransform rect = image.rectTransform;
            if (rect == null) continue;
            Vector2 size = rect.sizeDelta;
            if (Mathf.Abs(size.x) >= 1800f && Mathf.Abs(size.y) >= 1800f)
            {
                // 保留原透明度：这批大图层里可能混着透明点击遮罩，
                // 直接改成不透明会把 logo 和进度条盖住
                float originalAlpha = image.color.a;
                image.sprite = background;
                image.type = Image.Type.Simple;
                image.color = new Color(1f, 1f, 1f, originalAlpha);
            }
        }

        // 进度条所在的一定是主 UI Canvas，优先挂到它上面
        Canvas canvas = FillingBar != null ? FillingBar.GetComponentInParent<Canvas>() : null;
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        GameObject bar = new GameObject("DesertLoadingBar", typeof(RectTransform));
        bar.transform.SetParent(canvas.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.offsetMin = new Vector2(0f, -18f);
        barRect.offsetMax = new Vector2(0f, 0f);

        // 顶栏用戈壁色带：深褐 → 赤陶 → 沙金 → 亮沙 → 赭石
        Color[] band = new Color[]
        {
            new Color(0.30f, 0.18f, 0.12f),
            new Color(0.60f, 0.33f, 0.17f),
            new Color(0.84f, 0.53f, 0.25f),
            new Color(0.97f, 0.76f, 0.42f),
            new Color(0.74f, 0.46f, 0.22f)
        };
        for (int i = 0; i < band.Length; i++)
        {
            GameObject segment = new GameObject("DesertBand_" + i,
                typeof(RectTransform), typeof(Image));
            segment.transform.SetParent(barRect, false);
            RectTransform segmentRect = segment.GetComponent<RectTransform>();
            segmentRect.anchorMin = new Vector2(i / (float)band.Length, 0f);
            segmentRect.anchorMax = new Vector2((i + 1) / (float)band.Length, 1f);
            segmentRect.offsetMin = Vector2.zero;
            segmentRect.offsetMax = Vector2.zero;
            Image segmentImage = segment.GetComponent<Image>();
            segmentImage.color = band[i];
            segmentImage.raycastTarget = false;
        }

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TextMeshProUGUI[] existingTexts = FindObjectsOfType<TextMeshProUGUI>();
        if (existingTexts.Length > 0 && existingTexts[0].font != null)
        {
            font = existingTexts[0].font;
        }

        CreateLoadingText(canvas, font, "穿越戈壁沙丘", 0.76f, 66f, Color.white);
        CreateLoadingText(canvas, font, "风沙将至 · 守住绿洲", 0.69f, 34f,
            new Color(1f, 0.92f, 0.78f, 0.9f));
    }

    private void CreateLoadingText(Canvas canvas, TMP_FontAsset font, string content,
        float anchorY, float fontSize, Color color)
    {
        GameObject textObject = new GameObject("DesertLoadingText",
            typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(canvas.transform, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, anchorY);
        rect.anchorMax = new Vector2(0.5f, anchorY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1000f, 110f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
    }

    /// <summary>
    /// 运行时画一张戈壁暮色：深褐夜空 → 橙金地平线，一轮落日，起伏沙丘压在下半部。
    /// 贴到全屏大图层上会被拉伸，太阳按屏幕横向比例修正过，不会变成椭圆。
    /// </summary>
    private static Sprite CreateDesertBackground()
    {
        const int width = 128;
        const int height = 512;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];

        Color skyTop = new Color(0.18f, 0.11f, 0.10f);
        Color skyMid = new Color(0.62f, 0.32f, 0.18f);
        Color horizon = new Color(0.98f, 0.68f, 0.34f);
        Color sandTop = new Color(0.80f, 0.57f, 0.32f);
        Color sandBot = new Color(0.44f, 0.30f, 0.17f);
        Color sunColor = new Color(1f, 0.88f, 0.56f);

        // 落日中心（归一化坐标，v=0 在底部）；0.52 约等于手机屏幕的宽高比
        const float sunU = 0.68f;
        const float sunV = 0.64f;
        const float sunRadius = 0.075f;
        const float screenAspect = 0.52f;

        for (int y = 0; y < height; y++)
        {
            float v = y / (float)(height - 1);
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                // 沙丘地平线：两层起伏叠加
                float dune = 0.40f
                    + 0.035f * Mathf.Sin(u * 6.2f)
                    + 0.018f * Mathf.Sin(u * 13f + 1.7f);

                float r, g, b;
                if (v > dune)
                {
                    float t = Mathf.InverseLerp(dune, 1f, v);
                    Color sky = t < 0.5f
                        ? Color.Lerp(horizon, skyMid, t * 2f)
                        : Color.Lerp(skyMid, skyTop, (t - 0.5f) * 2f);
                    r = sky.r;
                    g = sky.g;
                    b = sky.b;

                    float du = (u - sunU) * screenAspect;
                    float dv = v - sunV;
                    float dist = Mathf.Sqrt(du * du + dv * dv);
                    if (dist < sunRadius)
                    {
                        r = sunColor.r;
                        g = sunColor.g;
                        b = sunColor.b;
                    }
                    else if (dist < sunRadius * 1.6f)
                    {
                        float glow = 1f - (dist - sunRadius) / (sunRadius * 0.6f);
                        r = Mathf.Lerp(r, sunColor.r, glow * 0.35f);
                        g = Mathf.Lerp(g, sunColor.g, glow * 0.35f);
                        b = Mathf.Lerp(b, sunColor.b, glow * 0.35f);
                    }
                }
                else
                {
                    float t = Mathf.InverseLerp(dune, 0f, v);
                    Color sand = Color.Lerp(sandTop, sandBot, t);
                    // 横向沙纹
                    float ripple = 0.94f + 0.06f * Mathf.Sin(u * 24f + v * 46f);
                    r = sand.r * ripple;
                    g = sand.g * ripple;
                    b = sand.b * ripple;
                }

                pixels[y * width + x] = new Color(
                    Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(texture, new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f), 100f);
    }

    private void Update()
    {
        if (FillingBar == null || SliderBar == null) return;

        // 关键修复：原判断是 `fillAmount != 1`，但 fillAmount 累加时浮点精度会让它
        // 从 0.99 直接跳到 1.00x（略大于 1），`!= 1` 永远成立，导致进度填满后
        // 永不进入跳转分支 —— 这就是 Loading 场景黑屏卡住的根因。
        // 改用 >= 1，保证填满后必定触发跳转。
        if (FillingBar.fillAmount < 1f)
        {
            FillingBar.fillAmount = Mathf.Min(1f, FillingBar.fillAmount + Time.deltaTime / TimeToNextLoad);
            SliderBar.value = FillingBar.fillAmount;
            // 进度条用沙金 ↔ 赤陶缓慢呼吸，保持戈壁主题
            float glow = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.4f);
            FillingBar.color = Color.Lerp(new Color(0.98f, 0.76f, 0.40f),
                new Color(0.90f, 0.50f, 0.22f), glow);
        }
        else if (CheckLoaded)
        {
            if (ControllerAnimation != null) ControllerAnimation.Play("CloudAnimation");
            StartCoroutine(LoadingNextScene());
            CheckLoaded = false;
        }
    }
    void ManagerAds()
    {
        // ListObjects 为空是正常配置（当前项目未用），无需打印 "Null" 污染 Console。
        if (ListObjects == null || ListObjects.Length == 0)
        {
            Debug.Log("[Loading] ListObjects 为空，跳过附加对象初始化");
        }
    }
    IEnumerator LoadingNextScene()
    {
        yield return new WaitForSeconds(1f);

        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextIndex < SceneManager.sceneCountInBuildSettings)
        {
            SceneManager.LoadScene(nextIndex);
        }
        else
        {
            // 已是最后一个场景，避免 LoadScene 索引越界抛异常
            Debug.LogWarning("[Loading] 已是 Build Settings 中最后一个场景，不再跳转");
        }
    }
}
