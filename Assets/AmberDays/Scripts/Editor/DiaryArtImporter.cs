using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 다이어리 UI PNG(Resources/UI/Diary) 임포트 설정: UI용 원본 품질 그대로.
    /// 압축 없음(가장자리·흰 테두리 보존), 밉맵 없음, 알파 투명 처리, Clamp, 2의 제곱 늘림 없음.
    /// </summary>
    public class DiaryArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/UI/")) return; // Diary, FishCodex, FishingBar
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
