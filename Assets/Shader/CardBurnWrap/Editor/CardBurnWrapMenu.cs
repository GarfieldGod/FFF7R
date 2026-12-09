using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FFF7R.VFX.EditorTools
{
    /// <summary>
    /// 一键创建「常驻全包围」焚毁特效（整张卡被火包住、只有内部在动）。
    ///
    /// 菜单：GameObject / VFX / Card Burn Wrap
    ///   选中一张卡牌再执行 → 挂到它下面；没选中 → 放到世界原点。
    ///
    /// 生成一个对象：CardBurnWrap（MeshFilter + MeshRenderer + CardBurnWrapFX），
    /// 尺寸烘在网格里、Transform 恒 (1,1,1)，只抬 Y（卡顶面 0.020 → 0.0265）。
    /// 建完**立刻就是全包围**（本版没有"点燃"阶段），想撤掉调 hide()。
    ///
    /// 和 GameObject/VFX/Card Burn 的区别：
    ///   Card Burn      进度改形状（四边往里烧 → 成灰），一次性；
    ///   Card Burn Wrap 形状恒定，一直在烧，适合"这张卡持续被销毁"的表现。
    /// </summary>
    public static class CardBurnWrapMenu
    {
        const string ShaderName = "FFF7/VFX/CardBurnWrap";
        const string ShaderFile = "CardBurnWrapFX";

        // 和 CardAura / CardBan / CardBurn 同一高度，叠在一张卡上不打架
        const float Lift = 0.0265f;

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
                return "Assets/Shader/CardBurnWrap/Materials";
            }
        }

        [MenuItem("GameObject/VFX/Card Burn Wrap", false, 2005)]
        static void Create(MenuCommand command)
        {
            if (Shader.Find(ShaderName) == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 Shader",
                    "没有找到 " + ShaderName + "。\n\n" +
                    "文件在、但整份 shader 解析失败时，Shader.Find 也会返回 null ——\n" +
                    "所以这条报错八成不是「没导入」，而是「导入了但编译不过」。\n\n" +
                    "① Console 里搜 Shader error\n" +
                    "② 最常见原因：[Header(...)] / [Enum(...)] 的括号里写了中文。\n" +
                    "③ 不想翻 Console 就跑：python VFX/tools/lint_shaders.py",
                    "知道了");
                return;
            }

            var go = new GameObject(
                "CardBurnWrap",
                typeof(MeshFilter),
                typeof(MeshRenderer),
                typeof(CardBurnWrapFX));

            Undo.RegisterCreatedObjectUndo(go, "Create Card Burn Wrap");

            var parent = command.context as GameObject;
            if (parent != null && !EditorUtility.IsPersistent(parent))
            {
                go.transform.SetParent(parent.transform, false);
                go.transform.localPosition = new Vector3(0f, Lift, 0f);
            }
            else
            {
                go.transform.position = new Vector3(0f, Lift, 0f);
            }

            go.transform.localRotation = Quaternion.identity;

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var fx = go.GetComponent<CardBurnWrapFX>();
            fx.Refit();

            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);

            Debug.Log("[CardBurnWrap] 已创建，尺寸 " + fx.cardSize.x + " × " + fx.cardSize.y + "。\n" +
                      "· 第一帧就是全包围（本版没有点燃阶段）。\n" +
                      "· 换颜色：双击 Materials/CardBurnWrap.mat 改「焦色 / 火焰颜色 / 白热核 / 卡边灼烧」。\n" +
                      "· 火环多厚 / 内部多密 / 游走多快：选中 CardBurnWrap，都在 CardBurnWrapFX 上。\n" +
                      "· 播放：fx.Play()（立刻全包围，一直烧），fx.Hide() 淡出收掉。");
        }

        static Material GetOrCreateMaterial()
        {
            string path = MatDir + "/CardBurnWrap.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && mat.shader != null && mat.shader.name == ShaderName) return mat;

            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
                AssetDatabase.Refresh();
            }

            mat = new Material(Shader.Find(ShaderName)) { name = "CardBurnWrap" };
            // 3D 卡牌必须做深度测试，否则这层火会飘到棋子和别的卡牌前面
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", 4f);

            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CardBurnWrap] 材质已生成：" + path);
            return mat;
        }
    }
}
