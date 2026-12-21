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
        ApplyRainbowTheme();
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
    /// 不新增图片资源：渐变背景运行时生成，替换场景里那批 2000×2000 的大图层；
    /// 再加七色顶栏与标题，和晚风版的沙滩加载页彻底区分开。
    /// </summary>
    private void ApplyRainbowTheme()
    {
        Sprite background = CreateRainbowBackground();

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

        GameObject bar = new GameObject("RainbowLoadingBar", typeof(RectTransform));
        bar.transform.SetParent(canvas.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.offsetMin = new Vector2(0f, -18f);
        barRect.offsetMax = new Vector2(0f, 0f);

        // 加载页继续用七彩条（纯装饰），玩法已收成 4 色，装饰色和玩法色互不影响
        Color[] spectrum = RainbowGame.Spectrum;
        for (int i = 0; i < spectrum.Length; i++)
        {
            GameObject segment = new GameObject("RainbowSegment_" + i,
                typeof(RectTransform), typeof(Image));
            segment.transform.SetParent(barRect, false);
            RectTransform segmentRect = segment.GetComponent<RectTransform>();
            segmentRect.anchorMin = new Vector2(i / (float)spectrum.Length, 0f);
            segmentRect.anchorMax = new Vector2((i + 1) / (float)spectrum.Length, 1f);
            segmentRect.offsetMin = Vector2.zero;
            segmentRect.offsetMax = Vector2.zero;
            Image segmentImage = segment.GetComponent<Image>();
            segmentImage.color = spectrum[i];
            segmentImage.raycastTarget = false;
        }

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TextMeshProUGUI[] existingTexts = FindObjectsOfType<TextMeshProUGUI>();
        if (existingTexts.Length > 0 && existingTexts[0].font != null)
        {
            font = existingTexts[0].font;
        }

        CreateLoadingText(canvas, font, "穿越戈壁沙丘", 0.76f, 66f, Color.white);
        CreateLoadingText(canvas, font, "四色轮转 · 闯关出发", 0.69f, 34f,
            new Color(1f, 1f, 1f, 0.88f));
    }

    private void CreateLoadingText(Canvas canvas, TMP_FontAsset font, string content,
        float anchorY, float fontSize, Color color)
    {
        GameObject textObject = new GameObject("RainbowLoadingText",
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

    private static Sprite CreateRainbowBackground()
    {
        const int width = 64;
        const int height = 512;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float t = y / (float)(height - 1);
            Color color = Color.HSVToRGB(t * 0.82f, 0.52f, 0.97f);
            // 轻微横向纹理，避免渐变过于平板
            float stripe = 0.96f + 0.04f * Mathf.Sin(y * 0.11f);
            color.r *= stripe;
            color.g *= stripe;
            color.b *= stripe;
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = color;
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
            // 进度条按色相流动，加载页也保持七色主题
            FillingBar.color = Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.25f, 1f), 0.75f, 1f);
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
