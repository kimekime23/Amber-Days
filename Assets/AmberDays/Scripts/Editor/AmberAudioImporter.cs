using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// Resources/Audio(게임 소리, GameAudio) 임포트 설정. 원본·가공은 Sound/ 와 Tools/SoundCheck.
    /// - bgm_*: 스트리밍(메모리에 통째로 안 올림), Vorbis
    /// - amb_*: 압축된 채로 메모리(반복 재생), Vorbis
    /// - sfx_*: 불러올 때 풀어 둠(짧고 자주 재생), 모노
    /// </summary>
    public class AmberAudioImporter : AssetPostprocessor
    {
        const string Dir = "Assets/AmberDays/Resources/Audio/";

        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            var p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(Dir)) return;
            var ai = (AudioImporter)assetImporter;
            var name = System.IO.Path.GetFileNameWithoutExtension(p);
            var s = ai.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.preloadAudioData = !name.StartsWith("bgm_");
            if (name.StartsWith("bgm_"))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.quality = 0.6f;
                ai.loadInBackground = true;
                ai.forceToMono = false;
            }
            else if (name.StartsWith("amb_"))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.quality = 0.5f;
                ai.forceToMono = true;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.quality = 0.6f;
                ai.forceToMono = true;
            }
            ai.defaultSampleSettings = s;
        }
    }
}
