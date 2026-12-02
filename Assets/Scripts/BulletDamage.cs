using UnityEngine;

/// <summary>
/// 子弹伤害载体：远程单位合成升级后伤害不同，
/// 由 RangeActor 在生成子弹时写入，Enemy 命中时读取。
/// 不挂到 prefab 上（运行时 AddComponent），避免改 prefab 引用。
/// </summary>
public class BulletDamage : MonoBehaviour
{
    public float Damage = 5f;
}
