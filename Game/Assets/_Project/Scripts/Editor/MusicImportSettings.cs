#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>Music loops in Resources/Music stream from disk (compressed) instead of being unpacked into memory.</summary>
    public class MusicImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.55f;
            importer.defaultSampleSettings = s;
        }
    }
}
#endif
