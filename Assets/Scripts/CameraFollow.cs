using UnityEngine;

/// <summary>
/// 摄像机跟随主角。
/// offset 是固定偏移（不要用运行时位置反推，否则出生点一改镜头就偏了）。
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public float smooth = 5f;
    public Vector3 offset = new Vector3(0f, 2.5f, -10f);   // 玩家在屏幕正中

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 want = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, want, smooth * Time.deltaTime);
    }
}