using Mirror;
using UnityEngine;

namespace ColdChain.Client
{
    /// <summary>
    /// 用于网络联调的最小本地玩家移动组件。
    /// 仅在当前对象属于本地玩家时读取键盘水平和垂直输入，并按帧修改玩家位置；
    /// 远端玩家不会读取本机输入，其位置变化由启用客户端权威的 NetworkTransform 负责上传、
    /// 经服务端转发并显示在其他客户端上。
    /// </summary>
    public sealed class NetworkPlayerMovement : NetworkBehaviour
    {
        [SerializeField]
        [Min(0f)]
        private float moveSpeed = 4f;

        private void Update()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            Vector3 direction = new Vector3(horizontal, 0f, vertical);
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            transform.position += direction * moveSpeed * Time.deltaTime;
        }
    }
}
