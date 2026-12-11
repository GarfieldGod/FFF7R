using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// AudioAssets 下所有音频的导入设置自动化。
///
/// 规则（按目录）：
///   Bgm/              → Streaming + Vorbis，保持原声道，不预加载
///   Board/Hand/Mulligan → DecompressOnLoad，强制单声道（3D 音效），预加载
///   UI/               → DecompressOnLoad，保持原声道（2D 音效），预加载
///
/// 时长 &lt; 0.15s 的一律走 PCM：解码开销为零，体积也就十几 KB。
/// （Hover 0.04s / Mulligan_Select 0.04s / ScoreCount 0.03s 这类用 ADPCM 或 Streaming 会听不见。）
/// </summary>
public sealed class AudioImportRule : AssetPostprocessor
{
    /// <summary>规则每次变更后 +1，Unity 下次加载工程会自动重导这批资源。</summary>
    public override uint GetVersion() => 4;

    const string RootFolder = "/AudioAssets/";
    const string AssetsPrefix = "Assets/";
    const float ShortClipSeconds = 0.15f;

    /// <summary>这些目录下的是棋盘/手上/换牌的音，一律单声道 + 3D 定位。</summary>
    static readonly string[] SpatialFolders = { "/Board/", "/Hand/", "/Mulligan/" };

    enum ClipRole { Bgm, SpatialSfx, FlatSfx }

    void OnPreprocessAudio()
    {
        AudioImporter ai = assetImporter as AudioImporter;
        if (ai == null) return;

        string path = assetPath.Replace('\\', '/');
        if (path.IndexOf(RootFolder, StringComparison.OrdinalIgnoreCase) < 0) return;

        Apply(ai, path);
        LogSummary(path, ai);
    }

    static void Apply(AudioImporter ai, string path)
    {
        ClipRole role = RoleOf(path);
        float duration = role == ClipRole.Bgm ? 0f : GetWavDuration(path);

        AudioImporterSampleSettings s = ai.defaultSampleSettings;

        switch (role)
        {
            case ClipRole.Bgm:
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                s.preloadAudioData = false;          // Streaming 与预加载互斥
                ai.forceToMono = false;
                ai.loadInBackground = true;
                break;

            case ClipRole.SpatialSfx:
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = duration > 0f && duration < ShortClipSeconds
                    ? AudioCompressionFormat.PCM
                    : AudioCompressionFormat.ADPCM;
                s.quality = 0.5f;
                s.preloadAudioData = true;
                ai.forceToMono = true;               // 3D 音效必须单声道，否则没有方位感
                ai.loadInBackground = false;
                break;

            default:
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = duration > 0f && duration < ShortClipSeconds
                    ? AudioCompressionFormat.PCM
                    : AudioCompressionFormat.ADPCM;
                s.quality = 0.5f;
                s.preloadAudioData = true;
                ai.forceToMono = false;              // UI 保留立体声
                ai.loadInBackground = false;
                break;
        }

        ai.defaultSampleSettings = s;
    }

    static ClipRole RoleOf(string path)
    {
        if (path.IndexOf("/Bgm/", StringComparison.OrdinalIgnoreCase) >= 0) return ClipRole.Bgm;

        for (int i = 0; i < SpatialFolders.Length; i++)
            if (path.IndexOf(SpatialFolders[i], StringComparison.OrdinalIgnoreCase) >= 0)
                return ClipRole.SpatialSfx;

        return ClipRole.FlatSfx;
    }

    // ─────────────────────────── 诊断 / 批量重导 ───────────────────────────

    [MenuItem("FFF7/音频/重导 AudioAssets")]
    static void ReimportAudioAssets()
    {
        string folder = "Assets/AudioAssets";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            Debug.LogError("[AudioImport] 找不到目录 " + folder);
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
        int done = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path)) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            done++;
        }

        AssetDatabase.Refresh();
        Debug.Log("[AudioImport] 已按规则重导 " + done + " 个音频");
    }

    /// <summary>把当前实际生效的导入设置打到 Console，用来核对规则有没有真的落下去。</summary>
    [MenuItem("FFF7/音频/打印导入设置")]
    static void LogCurrentSettings()
    {
        string folder = "Assets/AudioAssets";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            Debug.LogError("[AudioImport] 找不到目录 " + folder);
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
        Array.Sort(guids, (a, b) => string.CompareOrdinal(
            AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));

        var sb = new StringBuilder();
        sb.AppendLine("[AudioImport] path | loadType | format | preload | mono | ch | Hz | dur");

        int mono2Stereo = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (ai == null || clip == null) continue;

            AudioImporterSampleSettings s = ai.defaultSampleSettings;
            sb.Append(path.Substring(AssetsPrefix.Length))
              .Append(" | ").Append(s.loadType)
              .Append(" | ").Append(s.compressionFormat)
              .Append(" | ").Append(s.preloadAudioData)
              .Append(" | ").Append(ai.forceToMono)
              .Append(" | ").Append(clip.channels)
              .Append(" | ").Append(clip.frequency)
              .Append(" | ").Append(clip.length.ToString("0.000"))
              .AppendLine();

            if (clip.channels > 1 && ai.forceToMono) mono2Stereo++;
        }

        Debug.Log(sb.ToString());
        if (mono2Stereo > 0)
            Debug.LogWarning("[AudioImport] 有 " + mono2Stereo + " 个立体声文件被强制单声道，确认一下是不是放错了目录");
    }

    // ─────────────────────────── WAV 头解析 ───────────────────────────

    /// <summary>
    /// 直接读 RIFF 头算时长；失败返回 0（此时按 ADPCM 处理）。
    /// 必须把头部整块读进 byte[] 再解析——不能拿 BinaryReader 读、又去改底层 FileStream.Position：
    /// BinaryReader 有内部缓冲，跳过 chunk 后它的游标还停在旧位置，后续读到的是垃圾。
    /// </summary>
    static float GetWavDuration(string assetPath)
    {
        if (!assetPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return 0f;

        string rel = assetPath.StartsWith(AssetsPrefix, StringComparison.OrdinalIgnoreCase)
            ? assetPath.Substring(AssetsPrefix.Length)
            : assetPath;
        string full = Path.Combine(Application.dataPath, rel);

        try
        {
            byte[] head = new byte[4096];
            int len;
            using (FileStream fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                len = fs.Read(head, 0, head.Length);

            if (len < 44) return 0f;
            if (Encoding.ASCII.GetString(head, 0, 4) != "RIFF") return 0f;
            if (Encoding.ASCII.GetString(head, 8, 4) != "WAVE") return 0f;

            int channels = 0, sampleRate = 0, bits = 0, dataSize = 0;
            int pos = 12;

            while (pos + 8 <= len)
            {
                string id = Encoding.ASCII.GetString(head, pos, 4);
                int size = BitConverter.ToInt32(head, pos + 4);
                int body = pos + 8;

                if (id == "fmt ")
                {
                    if (body + 16 > len) break;
                    channels = BitConverter.ToInt16(head, body + 2);
                    sampleRate = BitConverter.ToInt32(head, body + 4);
                    bits = BitConverter.ToInt16(head, body + 14);
                }
                else if (id == "data")
                {
                    dataSize = size;
                    break;
                }

                if (size < 0) break;
                pos = body + size + (size & 1);                        // chunk 按偶数字节对齐
            }

            if (channels <= 0 || sampleRate <= 0 || bits <= 0 || dataSize <= 0) return 0f;

            int bytesPerFrame = channels * (bits / 8);
            return dataSize / (float)(sampleRate * bytesPerFrame);
        }
        catch (Exception)
        {
            return 0f;
        }
    }

    static void LogSummary(string path, AudioImporter ai)
    {
        // 导入时会刷 39 行太吵，这里保持精简。
        // 需要核对时走菜单「FFF7/音频/打印导入设置」。
        if (ai.defaultSampleSettings.compressionFormat == AudioCompressionFormat.PCM)
            Debug.Log("[AudioImport] " + path + " → PCM（短音，预解码）");
        else if (ai.defaultSampleSettings.loadType == AudioClipLoadType.Streaming)
            Debug.Log("[AudioImport] " + path + " → Streaming");
    }
}
