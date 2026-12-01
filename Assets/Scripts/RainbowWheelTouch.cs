using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 彩虹轮盘按钮的触摸监听：按下/抬起时给关卡放置逻辑让路，
/// 避免点色块的同时在地面上误放一个防守单位。
/// </summary>
public class RainbowWheelTouch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public RainbowGame Owner;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (Owner != null) Owner.SetWheelPointer(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (Owner != null) Owner.SetWheelPointer(false);
    }
}
