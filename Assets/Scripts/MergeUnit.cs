using System.Collections;
using UnityEngine;

/// <summary>
/// 沙丘合成塔：挂在已放置的防守单位上，记录类型、外观索引与合成等级。
///
/// 规则（穿越戈壁沙丘）：
/// - 按住已放置单位 0.5 秒升 1 级，花费 = 该类型塔的造价（路障 6 / 近战 13 / 远程 30）；
/// - 升级后换成 PoolAlly 里下一套外观，伤害每级 ×1.6、血量每级 ×1.5，上限 Lv8；
/// - 升级不改变单位类型，与沙暴玩法相互独立。
/// </summary>
public class MergeUnit : MonoBehaviour
{
    /// <summary>0 路障 / 1 近战 / 2 远程</summary>
    public int Kind;

    /// <summary>在 PoolAlly 对应数组中的索引，决定外观与成长空间</summary>
    public int Index;

    /// <summary>合成等级，从 1 开始</summary>
    public int Level = 1;

    /// <summary>等级上限（PoolAlly 数组长度 路障 12 / 近战 13 / 远程 14 都够用）</summary>
    public const int MaxLevel = 8;

    /// <summary>伤害成长：每级 +60%（1 / 1.6 / 2.56 ...）</summary>
    public static float DamageFor(int level)
    {
        return Mathf.Pow(1.6f, Mathf.Max(0, level - 1));
    }

    /// <summary>升级花费：按单位类型取初始造价（0 路障 6 / 1 近战 13 / 2 远程 30）。</summary>
    public static int CostForKind(int kind)
    {
        if (kind == 0) return 6;
        if (kind == 1) return 13;
        if (kind == 2) return 30;
        return 10;
    }

    /// <summary>血量成长：每级 +50%（1 / 1.5 / 2.25 ...）</summary>
    public static float HealthFor(int level)
    {
        return Mathf.Pow(1.5f, Mathf.Max(0, level - 1));
    }

    public float DamageMul
    {
        get { return DamageFor(Level); }
    }

    public float HealthMul
    {
        get { return HealthFor(Level); }
    }

    /// <summary>
    /// 把当前等级的血量写到实际承载血量的组件上。
    /// 远程 prefab 根节点上可能挂两个 HealthObject（历史遗留），只改第一个另一个还是 100，
    /// 敌人一碰就没了，等于白升级。
    /// </summary>
    public void ApplyHealth()
    {
        float hp = 100f * HealthMul;

        HealthObject[] hos = GetComponents<HealthObject>();
        for (int i = 0; i < hos.Length; i++)
        {
            if (hos[i] != null) hos[i].HealthCurrentObject = hp;
        }

        RangeActor range = GetComponent<RangeActor>();
        if (range != null) range.CurrentHealth = hp;
    }

    /// <summary>
    /// 升级瞬间「咚」地弹一下。
    /// 近战单位（MeeleActor）每帧把根节点 localScale 写成 (-1,1,1)/(1,1,1) 做左右翻面，
    /// 跟它抢根节点缩放会把朝向搞坏，所以近战跳过缩放动画。
    /// </summary>
    public void PlayPop()
    {
        if (!isActiveAndEnabled) return;
        if (GetComponent<MeeleActor>() != null) return;

        if (!hasBaseScale)
        {
            baseScale = transform.localScale;
            hasBaseScale = true;
        }
        StopAllCoroutines();
        StartCoroutine(PopRoutine());
    }

    private Vector3 baseScale = Vector3.one;
    private bool hasBaseScale;

    private IEnumerator PopRoutine()
    {
        float t = 0f;
        const float dur = 0.18f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            float s = Mathf.Lerp(1.35f, 1f, p * p);
            transform.localScale = baseScale * s;
            yield return null;
        }
        transform.localScale = baseScale;
    }
}
