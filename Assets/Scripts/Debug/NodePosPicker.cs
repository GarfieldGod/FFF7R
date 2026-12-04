using UnityEngine;

#if UNITY_EDITOR
[ExecuteAlways]
public class NodePosPicker : MonoBehaviour
{
    [SerializeField] RectTransform mapPic;
    [SerializeField] Vector2 normalizedPos;

    void FlushNormalized()
    {
        if (mapPic == null) return;

        Vector2 size = mapPic.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;

        Vector2 lp   = transform.localPosition;   // 相对 MapPic 的 pivot（在中心）
        var next = new Vector2(0.5f + lp.x / size.x, 0.5f + lp.y / size.y);
        if (Vector2.Distance(next, normalizedPos) < 1e-4f) return;

        normalizedPos = next;
    }

    [ContextMenu("打印归一化坐标")]
    void PrintNormalized()
    {
        Debug.Log($"[{name}] ({normalizedPos.x:F4}f, {normalizedPos.y:F4}f) size={mapPic.rect.size}", this);
    }

    void Update()
    {
        FlushNormalized();
    }
}
#endif