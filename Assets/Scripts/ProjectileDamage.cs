using UnityEngine;

/// <summary>
/// 远程单位发射的子弹所携带的伤害。
/// 伤害在发射瞬间算好（含合成等级与沙暴远程减半），命中时由 Enemy 直接读取。
/// 运行时挂到实例化出的子弹上，不需要改 prefab。
/// </summary>
public class ProjectileDamage : MonoBehaviour
{
    public float Damage = 5f;
}
