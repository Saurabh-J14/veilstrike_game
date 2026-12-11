#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Music loops in Resources/Music stay Vorbis-compressed in memory (well under 1 MB each) instead of being
    /// unpacked to raw audio. Not streamed: streaming reads from disk compete with scene loading on Android.
    /// </summary>
    public class MusicImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.55f;
            importer.defaultSampleSettings = s;
        }
    }
}
#endif
