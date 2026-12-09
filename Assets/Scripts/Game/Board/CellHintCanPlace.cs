using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CellHintCanPlace : MonoBehaviour
{
    [SerializeField] SpriteRenderer corner;
    [SerializeField] float breathCycle = 1.8f;
    [Range(0f, 1f)][SerializeField] float breathAlphaMin = 0.35f;
    [Range(0f, 2f)][SerializeField] float breathScaleMax = 1.1f;
    [Range(0f, 1f)][SerializeField] float breathScaleMin = 0.8f;
    [SerializeField] public Color Color = Color.white;

    Transform cornerRoot;
    Vector3 baseScale;

    void Awake()
    {
        cornerRoot = corner.transform;
        baseScale = cornerRoot.localScale;
    }

    void Update()
    {
        if (corner == null) return;

        // 相位取 Time.time 本身，不按格偏移：可落格是一批同时亮的，
        // 同频才读成「这些格都能落」，错相会像棋盘在抽搐。
        float w = Mathf.PI * 2f / Mathf.Max(breathCycle, 0.1f);
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * w);

        Color c = Color;
        c.a = Mathf.Lerp(breathAlphaMin, 1f, k);
        corner.color = c;

        cornerRoot.localScale = baseScale * Mathf.Lerp(breathScaleMin, breathScaleMax, k);
    }

    public void SetActive(bool active)
    {
        if (gameObject.activeSelf == active) return;
        gameObject.SetActive(active);
    }
}
