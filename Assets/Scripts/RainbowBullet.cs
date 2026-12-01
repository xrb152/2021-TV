using UnityEngine;

/// <summary>
/// 远程单位发射的子弹所携带的颜色。
/// 运行时挂到实例化出的子弹上，不需要改 prefab。
/// </summary>
public class RainbowBullet : MonoBehaviour
{
    public int ColorIndex = -1;
    public float Damage = 5f;
}
