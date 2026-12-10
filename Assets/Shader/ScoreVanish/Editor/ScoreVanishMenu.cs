using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FFF7R.VFX.EditorTools
{
    /// <summary>
    /// 一键创建分数消散（覆盖 → 隐藏下层 → 炭化 → 从外沿烧散）。
    ///
    /// 菜单：GameObject / VFX / Score Vanish
    ///   **选中分数牌根节点**（ScoreGrid）再执行 → 挂到它下面并自动量半径；
    ///   没选中 → 放到世界原点（半径用默认 0.12 m）。
    ///
    /// 生成的就是一个对象：
    ///   ScoreVanish  ← MeshFilter + MeshRenderer + ScoreVanishFX
    ///   （quad 与 SpriteRenderer 共面、躺在局部 XY 平面，Transform 恒 1,1,1）
    ///
    /// 建完停在第 0 帧（什么都不显示）。想立刻看效果：
    ///   选中 ScoreVanish，把「总进度」拖到 0.10 / 0.55 / 0.85。
    /// </summary>
    public static class ScoreVanishMenu
    {
        const string ShaderName = "FFF7/VFX/ScoreVanish";
        const string ShaderFile = "ScoreVanishFX";     // 用来反查 shader 落在工程哪个目录

        // 朝摄像机方向（局部 -Z）抬 2 mm，避免和 SpriteRenderer 同深度打架。
        // 牌面朝向由父级决定，所以这里用**局部** Z，不是世界 Y。
        const float Lift = -0.002f;

        static string MatDir
        {
            get
            {
                foreach (var guid in AssetDatabase.FindAssets(ShaderFile + " t:Shader"))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(path) == ShaderFile)
                        return Path.GetDirectoryName(path).Replace('\\', '/') + "/Materials";
                }
                return "Assets/Shader/ScoreVanish/Materials";     // 兜底，正常走不到
            }
        }

        [MenuItem("GameObject/VFX/Score Vanish", false, 2006)]
        static void Create(MenuCommand command)
        {
            if (Shader.Find(ShaderName) == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 Shader",
                    "没有找到 " + ShaderName + "。\n\n" +
                    "文件在、但整份 shader 解析失败时，Shader.Find 也会返回 null ——\n" +
                    "所以这条报错八成不是「没导入」，而是「导入了但编译不过」。\n\n" +
                    "① Console 里搜 Shader error（完整报错在 %LOCALAPPDATA%\\Unity\\Editor\\Editor.log）\n" +
                    "② 最常见原因：[Header(...)] / [Enum(...)] 的括号里写了中文。\n" +
                    "   attribute 只许 ASCII，中文要放进属性自己的引号标签里。\n" +
                    "③ 不想翻 Console 就跑：python VFX/tools/lint_shaders.py",
                    "知道了");
                return;
            }

            var go = new GameObject(
                "ScoreVanish",
                typeof(MeshFilter),
                typeof(MeshRenderer),
                typeof(ScoreVanishFX));

            Undo.RegisterCreatedObjectUndo(go, "Create Score Vanish");

            var parent = command.context as GameObject;
            if (parent != null && !EditorUtility.IsPersistent(parent))
            {
                go.transform.SetParent(parent.transform, false);   // 跟着那块分数牌走
                go.transform.localPosition = new Vector3(0f, 0f, Lift);
            }
            else
            {
                go.transform.position = new Vector3(0f, 0f, Lift);
            }

            go.transform.localRotation = Quaternion.identity;

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var fx = go.GetComponent<ScoreVanishFX>();
            // 父级就是分数牌根（选中它时）。没选中就自己当根，别去抓全场景的 SR
            if (parent != null && !EditorUtility.IsPersistent(parent)) fx.targetRoot = parent.transform;
            fx.Refit();                                            // 半径 / 参数立刻写进去

            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);

            Debug.Log("[ScoreVanish] 已创建，牌半径 " + fx.Radius.ToString("F4") + " m，quad 半宽 " +
                      (fx.Radius * (1f + 2f * fx.padding)).ToString("F4") + " m。\n" +
                      "· 半径是**自动量**的：取 targetRoot 下所有 SpriteRenderer bounds 的并集（含光晕层）。\n" +
                      "  量出来不对就手填 radiusOverride。\n" +
                      "· 覆盖壳颜色（shellColor）取分数牌自己的主色 —— 默认是蓝灰，紫色牌记得改。\n" +
                      "· **隐藏下层的时刻 = 总进度 0.12**（coverEnd）：此刻整盘已经不透明，关 SR 看不见跳变。\n" +
                      "· 播放：fx.Play()（默认 1.6 s），或 fx.SetProgress(0..1) 外部驱动。\n" +
                      "· 要在盖满那一帧回话：fx.Play(() => { … }) —— 回调**在下层已隐藏之后**才发。\n" +
                      "· 对象池复用前调 fx.RestoreTargets()（Play() 也会先恢复），否则数字永远是空的。\n" +
                      "· 编辑器预览：拖「总进度」到 0.10（正在覆盖）/ 0.55（灰壳）/ 0.85（正在烧散）。");
        }

        static Material GetOrCreateMaterial()
        {
            string path = MatDir + "/ScoreVanish.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && mat.shader != null && mat.shader.name == ShaderName) return mat;

            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
                AssetDatabase.Refresh();
            }

            mat = new Material(Shader.Find(ShaderName)) { name = "ScoreVanish" };
            // 世界空间的分数牌要参与深度测试，否则这层会盖到棋盘前面的东西上
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", 4f);

            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ScoreVanish] 材质已生成：" + path);
            return mat;
        }
    }
}
