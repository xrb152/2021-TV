using Spine.Unity;
using UnityEngine;

/// <summary>
/// 给已放置的单位锁定一个颜色。
/// 放置瞬间取玩家当前选中的颜色，之后不再随全局切色变化，
/// 这样可以用不同颜色的单位并行应对不同颜色的敌人，而不是靠手速来回切。
/// 点击已有单位可重涂成当前色。
/// </summary>
public class UnitColor : MonoBehaviour
{
    public int ColorIndex = -1;

    private const float RingAlpha = 0.55f;

    private SpriteRenderer ring;
    private Renderer sourceRenderer;   // 骨骼渲染器，用来量尺寸和取排序层
    private float ringPhase;
    private bool ringSized;            // 是否已经用真实包围盒校准过一次
    private Vector3 ringBaseScale = Vector3.one;
    private float paintPulse;          // 刷色瞬间的放大脉冲，0 = 静止

    /// <summary>放置时调用：继承当前色并挂上脚下色环。</summary>
    public static UnitColor AttachTo(GameObject unit)
    {
        if (unit == null) return null;

        UnitColor unitColor = unit.GetComponent<UnitColor>();
        if (unitColor == null) unitColor = unit.AddComponent<UnitColor>();

        RainbowGame rainbow = RainbowGame.Instance != null ? RainbowGame.Instance : RainbowGame.Ensure();
        int index = rainbow != null ? rainbow.CurrentColorIndex : 0;
        unitColor.Paint(index);
        return unitColor;
    }

    /// <summary>把单位改成指定颜色，色环即时跟随。</summary>
    public void Paint(int index)
    {
        if (index < 0 || index >= RainbowGame.Palette.Length) return;

        ColorIndex = index;
        EnsureRing();
        if (ring == null) return;

        Color color = RainbowGame.Palette[index];
        ring.color = new Color(color.r, color.g, color.b, RingAlpha);

        // 刷色/放置时弹一下，拖动划过一整排能连着听到看到「啵啵啵」
        paintPulse = 1f;
    }

    /// <summary>重涂成玩家当前选中的颜色；颜色没变返回 false。</summary>
    public bool PaintCurrent()
    {
        RainbowGame rainbow = RainbowGame.Instance;
        if (rainbow == null) return false;
        if (rainbow.CurrentColorIndex == ColorIndex) return false;

        Paint(rainbow.CurrentColorIndex);
        return true;
    }

    /// <summary>刷子划过时的脉冲：颜色没变也弹一下，让玩家知道刷到了这一只。</summary>
    public void Pulse()
    {
        paintPulse = 1f;
    }

    private void EnsureRing()
    {
        if (ring != null) return;

        // 色环跟着骨骼的排序层和序号走，避免被路面盖住或被建筑压住
        Renderer source = null;
        SkeletonAnimation skeleton = GetComponentInChildren<SkeletonAnimation>();
        if (skeleton != null) source = skeleton.GetComponent<Renderer>();
        if (source == null) source = GetComponentInChildren<Renderer>();

        int order = source != null ? source.sortingOrder : 0;
        int layer = source != null ? source.sortingLayerID : 0;

        // 不同等级的模型身高差很多，按实际包围盒量一圈，别写死尺寸
        sourceRenderer = source;

        // 单位预制体根节点带 -90°X 旋转（Spine 需要），Sprite 直接挂上去会躺平看不见，
        // 所以先套一个世界朝向的容器，y 才是真正的向上。
        GameObject anchor = new GameObject("UnitColorVisual");
        anchor.transform.SetParent(transform, false);
        anchor.transform.rotation = Quaternion.identity;
        anchor.transform.localScale = Vector3.one;

        GameObject go = new GameObject("ColorRing");
        go.transform.SetParent(anchor.transform, false);

        ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = RainbowGame.DotSprite;
        ring.sortingLayerID = layer;
        ring.sortingOrder = order;
        ringPhase = Random.Range(0f, Mathf.PI * 2f);

        ApplyRingSize();
    }

    /// <summary>按模型实际大小摆放色环。Spine 的包围盒首帧可能还没算好，所以 Update 里会再校准一次。</summary>
    private void ApplyRingSize()
    {
        if (ring == null) return;

        float width = 0.55f;
        float footOffset = 0f;
        if (sourceRenderer != null)
        {
            Bounds bounds = sourceRenderer.bounds;
            if (bounds.size.x > 0.01f)
            {
                width = Mathf.Clamp(bounds.size.x * 1.08f, 0.22f, 1.8f);
                footOffset = bounds.min.y - transform.position.y;
            }
        }

        // 父节点若带缩放，localScale 要除掉它，否则色环会跟着放大
        Vector3 lossy = transform.lossyScale;
        float scaleX = Mathf.Abs(lossy.x) > 0.0001f ? Mathf.Abs(lossy.x) : 1f;
        float scaleY = Mathf.Abs(lossy.y) > 0.0001f ? Mathf.Abs(lossy.y) : 1f;

        ring.transform.localPosition = new Vector3(0f, footOffset / scaleY + 0.02f, -0.05f);
        ringBaseScale = new Vector3(width / scaleX, width * 0.34f / scaleY, 1f);
        ring.transform.localScale = ringBaseScale;
    }

    private void Update()
    {
        if (ring == null) return;

        // 首帧校准一次：放置瞬间 Spine 的 bounds 可能还是空的
        if (!ringSized)
        {
            ringSized = true;
            ApplyRingSize();
        }

        if (paintPulse > 0f)
        {
            paintPulse = Mathf.Max(0f, paintPulse - Time.deltaTime * 5f);
            float pop = 1f + paintPulse * 0.4f;
            ring.transform.localScale = new Vector3(ringBaseScale.x * pop, ringBaseScale.y * pop, 1f);
        }

        float wave = Mathf.Sin(Time.time * 2.2f + ringPhase);
        Color color = ring.color;
        color.a = RingAlpha + wave * 0.07f;
        ring.color = color;
    }
}
