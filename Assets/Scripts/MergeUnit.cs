using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 合成守卫：挂在已放置的防守单位上，记录类型、外观索引与合成等级。
///
/// 规则：选中某类单位后，点一下场上同类的已有单位 → 该单位升 1 级（花掉一次放置的能量）。
/// 升级后换成 PoolAlly 里下一套外观，伤害/血量按等级放大：
///   伤害 每级 ×1.6（Lv8 ≈ ×16.8），血量 每级 ×1.5（Lv8 ≈ ×17.1）
/// 等级上限 8（Prefab 数组长度 路障 12 / 近战 13 / 远程 14 都够用）。
/// </summary>
public class MergeUnit : MonoBehaviour
{
    /// <summary>0=路障 1=近战 2=远程</summary>
    public int Kind;

    /// <summary>在 PoolAlly 对应数组中的索引，决定外观与成长空间</summary>
    public int Index;

    /// <summary>合成等级，从 1 开始</summary>
    public int Level = 1;

    /// <summary>伤害倍率（近战/远程生效）</summary>
    public float DamageMul = 1f;

    /// <summary>血量倍率（路障/远程生效）</summary>
    public float HealthMul = 1f;

    /// <summary>硬上限，防止数组边界之外的意外升级</summary>
    public const int MaxLevel = 8;

    private static readonly List<MergeUnit> All = new List<MergeUnit>();

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>伤害成长：每级 +60%（1 / 1.6 / 2.56 ...）</summary>
    public static float DamageFor(int level)
    {
        return Mathf.Pow(1.6f, Mathf.Max(0, level - 1));
    }

    /// <summary>血量成长：每级 +50%（1 / 1.5 / 2.25 ...）</summary>
    public static float HealthFor(int level)
    {
        return Mathf.Pow(1.5f, Mathf.Max(0, level - 1));
    }

    /// <summary>
    /// 在落点附近找可以合成的目标：同类型、未满级。
    /// level 传 &lt;= 0 表示不限等级（低等级喂给高等级）。
    /// 返回距离最近的一个，没有则返回 null。
    /// </summary>
    public static MergeUnit FindMergeTarget(Vector2 pos, float radius, int kind, int level)
    {
        MergeUnit best = null;
        float bestSqr = radius * radius;
        for (int i = 0; i < All.Count; i++)
        {
            MergeUnit u = All[i];
            if (u == null) continue;
            if (u.Kind != kind) continue;
            if (level > 0 && u.Level != level) continue;
            if (u.Level >= MaxLevel) continue;
            float d = ((Vector2)u.transform.position - pos).sqrMagnitude;
            if (d <= bestSqr)
            {
                bestSqr = d;
                best = u;
            }
        }
        return best;
    }

    /// <summary>场上某类型的单位数量（排查用）</summary>
    public static int CountOf(int kind)
    {
        int n = 0;
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] != null && All[i].Kind == kind) n++;
        }
        return n;
    }

    /// <summary>
    /// 把当前等级的伤害/血量倍率写到自己身上的实际组件里。
    /// 路障与远程靠 HealthObject / RangeActor 承载血量，近战/远程伤害在攻击脚本里读取本组件。
    /// 外观变化由 LevelManager 换成 PoolAlly 里下一套 prefab 完成，这里不碰 transform。
    /// </summary>
    public void ApplyToSelf()
    {
        float hp = 100f * HealthMul;

        // 远程 prefab 根节点上挂着两个 HealthObject（历史遗留），
        // 只改第一个的话另一个还是 100，敌人一碰就没了，等于白升级。
        HealthObject[] hos = GetComponents<HealthObject>();
        for (int i = 0; i < hos.Length; i++)
        {
            if (hos[i] != null) hos[i].HealthCurrentObject = hp;
        }

        RangeActor ra = GetComponent<RangeActor>();
        if (ra != null) ra.CurrentHealth = hp;
    }

    /// <summary>
    /// 升级瞬间"咚"地弹一下。
    /// 注意：近战单位（MeeleActor）每帧把根节点 localScale 写成 (-1,1,1)/(1,1,1) 做左右翻面，
    /// 跟它抢根节点缩放会把朝向搞坏，所以近战跳过缩放动画，只保留音效和外观替换。
    /// </summary>
    public void PlayPop()
    {
        if (!isActiveAndEnabled) return;
        if (meeleChecked == false)
        {
            meeleChecked = true;
            hasMeele = GetComponent<MeeleActor>() != null;
        }
        if (hasMeele) return;

        baseScale = transform.localScale;
        StopAllCoroutines();
        StartCoroutine(PopRoutine());
    }

    private Vector3 baseScale = Vector3.one;
    private bool hasMeele;
    private bool meeleChecked;

    private System.Collections.IEnumerator PopRoutine()
    {
        float t = 0f;
        const float dur = 0.18f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            // 从 1.35 倍回落，看起来像"咚"地一下
            float s = Mathf.Lerp(1.35f, 1f, p * p);
            transform.localScale = baseScale * s;
            yield return null;
        }
        transform.localScale = baseScale;
    }
}
