using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-1000)]
public class SceneSingletonGuard : MonoBehaviour
{
    void Awake()
    {
        var myScene = gameObject.scene;

        // 别的场景已经有 EventSystem 了 → 关掉自己这份，让常驻的那份负责输入
        var es = GetComponent<EventSystem>();
        if (es != null && FindObjectsOfType<EventSystem>(true).Any(e => e.gameObject.scene != myScene))
            es.enabled = false;

        var al = GetComponent<AudioListener>();
        if (al != null && FindObjectsOfType<AudioListener>(true).Any(a => a.gameObject.scene != myScene))
            al.enabled = false;
    }
}
