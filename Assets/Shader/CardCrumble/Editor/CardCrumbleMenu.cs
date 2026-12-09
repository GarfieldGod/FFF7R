using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FFF7R.VFX.EditorTools
{
    /// <summary>
    /// 一键创建卡牌焚毁·烧尽（火包住卡 → 烧透成灰 → 灰从轮廓往里退干净）。
    ///
    /// 菜单：GameObject / VFX / Card Crumble
    ///   选中一张卡牌再执行 → 挂到它下面；没选中 → 放到世界原点。
    ///
    /// 生成的就是一个对象：
    ///   CardCrumble   ← MeshFilter + MeshRenderer + CardCrumbleFX（网格按尺寸建，躺在 XZ 平面）
    ///
    /// 尺寸烘在网格里、Transform 恒为 (1,1,1)，不用手调；位置只抬 Y（卡牌顶面 0.020 → 抬到 0.0265）。
    /// 建完就停在第 0 帧，想立刻看效果：
    ///   选中 CardCrumble，把 Inspector 上的「总进度」拖到 0.5 / 0.85，或者在代码里 Play()。
    /// </summary>
    public static class CardCrumbleMenu
    {
        const string ShaderName = "FFF7/VFX/CardCrumble";
        const string ShaderFile = "CardCrumbleFX";     // 用来反查 shader 落在工程哪个目录

        // 卡牌顶面 0.020（见 Models/CONTRACT.md），再抬 6.5 mm 避免和卡面 z-fighting。
        // 和 CardAura / CardBan / CardBurn 用同一个高度：叠在一张卡上时不要互相打架。
        const float Lift = 0.0265f;

        // 材质不写死路径：跟着 shader 走，放它旁边的 Materials/ 下。
        // 这样整个 CardCrumble 文件夹可以随便放（Assets/Shader/、Assets/VFX/…），不用改脚本。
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
                return "Assets/Shader/CardCrumble/Materials";     // 兜底，正常走不到
            }
        }

        [MenuItem("GameObject/VFX/Card Crumble", false, 2005)]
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
                "CardCrumble",
                typeof(MeshFilter),
                typeof(MeshRenderer),
                typeof(CardCrumbleFX));

            Undo.RegisterCreatedObjectUndo(go, "Create Card Crumble");

            var parent = command.context as GameObject;
            if (parent != null && !EditorUtility.IsPersistent(parent))
            {
                go.transform.SetParent(parent.transform, false);   // 跟着那张卡走
                go.transform.localPosition = new Vector3(0f, Lift, 0f);
            }
            else
            {
                go.transform.position = new Vector3(0f, Lift, 0f);
            }

            go.transform.localRotation = Quaternion.identity;      // 网格本来就躺在 XZ 平面，不用转

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var fx = go.GetComponent<CardCrumbleFX>();
            fx.Refit();                                            // 尺寸 / 参数立刻写进去，不等下一帧

            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);

            Debug.Log("[CardCrumble] 已创建，尺寸 " + fx.cardSize.x + " × " + fx.cardSize.y +
                      "，quad " + fx.cardSize.x * (1f + 2f * fx.padding) + " × " +
                      fx.cardSize.y * (1f + 2f * fx.padding) + "。\n" +
                      "· Y 已抬到 " + Lift + "（相对父级）。如果父级原点在卡牌中面而不是棋盘面，" +
                      "把它改成 0.0085。\n" +
                      "· quad 比卡每边大 6%%（CardBurn 是 5%%）：多出来那点只放卡外光晕与烧尽边界的辉光。\n" +
                      "· 换颜色：双击 Materials/CardCrumble.mat 改「焦色 / 火焰颜色 / 白热核 / 卡边灼烧」。\n" +
                      "· 烧尽参差 / 边缘厚度 / 边缘亮度：选中 CardCrumble，都在 CardCrumbleFX 上。\n" +
                      "· 播放：fx.Play()（默认 1.9 s），或 fx.SetProgress(0..1) 外部驱动。\n" +
                      "· **销毁卡牌的时机是 fx.AshProgress 刚过 0**（默认 p≈0.66）：\n" +
                      "  从那一刻起灰从边缘被吃掉，再晚就会露出下面那张完整的卡面。\n" +
                      "· 编辑器预览：拖 Inspector 上的「总进度」到 0.80 / 0.92 看烧尽。");
        }

        static Material GetOrCreateMaterial()
        {
            string path = MatDir + "/CardCrumble.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && mat.shader != null && mat.shader.name == ShaderName) return mat;

            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
                AssetDatabase.Refresh();
            }

            mat = new Material(Shader.Find(ShaderName)) { name = "CardCrumble" };
            // 3D 卡牌必须做深度测试，否则这层火会飘到棋子和别的卡牌前面
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", 4f);

            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CardCrumble] 材质已生成：" + path);
            return mat;
        }
    }
}
