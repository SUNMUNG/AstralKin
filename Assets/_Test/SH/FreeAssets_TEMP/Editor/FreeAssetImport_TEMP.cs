using UnityEditor;
using UnityEngine;

namespace AstralKin.TestSH.EditorTools
{
    /// <summary>
    /// TEMP: 임시 무료 에셋(FreeAssets_TEMP 폴더)의 그림을 픽셀 그림답게 들여온다 (점 필터, 압축 없음, 밉맵 없음).
    /// 그림은 실행 중에 칸으로 잘라 쓰므로(FreeAssets_TEMP.cs) 스프라이트 하나로만 들여온다.
    /// 최종 그림이 나오면 이 폴더째 지운다.
    /// </summary>
    public class FreeAssetImport_TEMP : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/FreeAssets_TEMP/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
        }
    }
}
