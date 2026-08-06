using UnityEngine;

namespace ColdChain.Client
{
    /// <summary>
    /// 当前渲染帧内归一化后的本地玩家输入。桌面键鼠和移动端触摸最终都转换为该结构，
    /// 使移动、相机与交互逻辑不需要感知具体输入设备。
    /// </summary>
    public struct PlayerInputFrame
    {
        public Vector2 Move;
        public Vector2 LookDelta;
        public bool InteractPressed;
        public bool ToggleViewPressed;
    }
}
