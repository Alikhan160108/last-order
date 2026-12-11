using UnityEditor;
using UnityEngine;

namespace LastOrder.EditorTools
{
    public class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        const string ArtRoot = "Assets/_Project/Art/";
        const string PropsRoot = ArtRoot + "PolyHaven/";
        const string SurfacesRoot = ArtRoot + "Textures/";
        const string ModelsRoot = "Assets/_Project/Models/";
        const string AudioRoot = "Assets/_Project/Audio/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);

            importer.mipmapEnabled = true;
            bool surface = assetPath.StartsWith(SurfacesRoot);
            importer.anisoLevel = surface ? 8 : 4;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = 80;
            importer.maxTextureSize = 1024;

            if (file.EndsWith("_normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (file.EndsWith("_ms") || file.EndsWith("_occ"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = file.EndsWith("_albedo") && assetPath.EndsWith(".png");
            }
        }

        void OnPreprocessModel()
        {
            var importer = (ModelImporter)assetImporter;
            if (assetPath.StartsWith(PropsRoot))
            {
                importer.bakeAxisConversion = true;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.importVisibility = false;
                importer.isReadable = false;
                importer.meshCompression = ModelImporterMeshCompression.Low;
                importer.meshOptimizationFlags = MeshOptimizationFlags.Everything;
                importer.animationType = ModelImporterAnimationType.None;
                importer.addCollider = false;
            }
            else if (assetPath.StartsWith(ModelsRoot))
            {
                importer.importCameras = false;
                importer.importLights = false;
                importer.isReadable = false;
                importer.meshCompression = ModelImporterMeshCompression.Low;
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioRoot)) return;
            var importer = (AudioImporter)assetImporter;
            bool music = assetPath.Contains("/Music/") || assetPath.Contains("/Ambience/");
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music ? 0.6f : 0.75f;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.preloadAudioData = !music;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;
            importer.loadInBackground = music;
        }
    }
}
