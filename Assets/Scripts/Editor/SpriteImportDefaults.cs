using UnityEditor;
using UnityEngine;

namespace AstralKin.EditorTools
{
    /// <summary>
    /// 픽셀 아트용 스프라이트 가져오기 기본값 (SH 개발 기획서 1단계).
    /// 프로젝트에 처음 들어오는 그림 파일에 Point 필터, 압축 없음, PPU 32를 자동으로 넣는다.
    /// 이미 가져온 그림은 건드리지 않는다. 기존 그림에 다시 넣으려면
    /// 그림을 선택하고 메뉴 AstralKin > 스프라이트 기본값 적용 (선택한 그림)을 누른다.
    /// </summary>
    public class SpriteImportDefaults : AssetPostprocessor
    {
        /// <summary>1유닛에 들어가는 픽셀 수. 카메라(Pixel Perfect Camera)의 Assets PPU와 같아야 한다.</summary>
        public const int PixelsPerUnit = 32;

        void OnPreprocessTexture()
        {
            // 처음 가져올 때만 적용한다. 그 뒤에 사람이 바꾼 설정은 존중한다.
            if (!assetImporter.importSettingsMissing) return;
            if (!assetPath.StartsWith("Assets/")) return;

            var importer = (TextureImporter)assetImporter;
            Apply(importer);
        }

        /// <summary>스프라이트 기본값을 넣는다. 노멀맵 같은 특수 텍스처는 건드리지 않는다.</summary>
        public static bool Apply(TextureImporter importer)
        {
            if (importer.textureType != TextureImporterType.Default &&
                importer.textureType != TextureImporterType.Sprite)
                return false;

            importer.textureType = TextureImporterType.Sprite;
            // 여러 장으로 잘라 둔 시트(Multiple)는 그대로 두고, 처음이면 한 장(Single)으로.
            if (importer.spriteImportMode == SpriteImportMode.None)
                importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            return true;
        }

        [MenuItem("AstralKin/스프라이트 기본값 적용 (선택한 그림)")]
        static void ApplyToSelection()
        {
            int count = 0;
            foreach (var guid in Selection.assetGUIDs)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer && Apply(importer))
                {
                    importer.SaveAndReimport();
                    count++;
                }
            }
            Debug.Log($"[SpriteImportDefaults] 그림 {count}개에 Point 필터, 압축 없음, PPU {PixelsPerUnit}을 적용했습니다.");
        }

        [MenuItem("AstralKin/스프라이트 기본값 적용 (선택한 그림)", true)]
        static bool ApplyToSelectionValidate()
        {
            foreach (var guid in Selection.assetGUIDs)
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter)
                    return true;
            return false;
        }
    }
}
