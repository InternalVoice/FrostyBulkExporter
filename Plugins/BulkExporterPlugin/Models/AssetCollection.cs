using FrostySdk.Managers;
using BulkExporterPlugin.Exporters;
using System.Collections.Generic;
using System.Linq;

namespace BulkExporterPlugin.Models
{
    public class AssetCollection
    {
        public IEnumerable<EbxAssetEntry> Meshes { get; set; }
        public IEnumerable<EbxAssetEntry> SkinnedMeshes { get; set; }
        public IEnumerable<EbxAssetEntry> Textures { get; set; }
        public IEnumerable<EbxAssetEntry> Audios { get; set; }

        public static AssetCollection FromEntries(IEnumerable<EbxAssetEntry> entries)
        {
            var byType = entries.ToLookup(asset => asset.Type);
            return new AssetCollection
            {
                Meshes = Exporter.MeshAssetTypes.SelectMany(type => byType[type]).ToList(),
                SkinnedMeshes = Exporter.SkinnedMeshAssetTypes.SelectMany(type => byType[type]).ToList(),
                Textures = Exporter.TextureAssetTypes.SelectMany(type => byType[type]).ToList(),
                Audios = Exporter.AudioAssetTypes.SelectMany(type => byType[type]).ToList()
            };
        }

        public AssetCount GetCounts()
        {
            return new AssetCount
            {
                MeshCount = Meshes.Count(),
                SkinnedMeshCount = SkinnedMeshes.Count(),
                TextureCount = Textures.Count(),
                AudioCount = Audios.Count(),
            };
        }
    }
}
