using FrostySdk.Interfaces;
using FrostySdk.Managers;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Frosty.Core.Controls;
using Frosty.Core;
using System.Windows.Media;
using System.Linq;
using System.Collections.Generic;
using BulkExporterPlugin.Exporters;
using BulkExporterPlugin.Models;
using BulkExporterPlugin.Windows;
using Microsoft.Win32;

namespace BulkExporterPlugin.Editors
{
    [TemplatePart(Name = PART_SelectedDataExplorer, Type = typeof(FrostyDataExplorer))]
    [TemplatePart(Name = PART_DataExplorer, Type = typeof(FrostyDataExplorer))]
    [TemplatePart(Name = PART_Mesh, Type = typeof(CheckBox))]
    [TemplatePart(Name = PART_SkinnedMesh, Type = typeof(CheckBox))]
    [TemplatePart(Name = PART_Audio, Type = typeof(CheckBox))]
    [TemplatePart(Name = PART_Texture, Type = typeof(CheckBox))]
    [TemplatePart(Name = PART_LoadTsv, Type = typeof(Button))]
    [TemplatePart(Name = PART_ExportButton, Type = typeof(Button))]
    public class BulkExporter : FrostyBaseEditor
    {
        public override ImageSource Icon => BulkExporterMenuExtension.imageSource;

        private const string PART_SelectedDataExplorer = "PART_SelectedDataExplorer";
        private const string PART_DataExplorer = "PART_DataExplorer";
        private const string PART_Texture = "PART_Texture";
        private const string PART_Mesh = "PART_Mesh";
        private const string PART_SkinnedMesh = "PART_SkinnedMesh";
        private const string PART_Audio = "PART_Audio";
        private const string PART_LoadTsv = "PART_LoadTsv";
        private HashSet<EbxAssetEntry> _manifestAssets;
        private const string PART_ExportButton = "PART_ExportButton";

        private List<string> _included_paths = new List<string>();
        private List<string> _excluded_paths = new List<string>();

        private string[] _assetTypefilter;
        private IEnumerable<EbxAssetEntry> _allAssets = Array.Empty<EbxAssetEntry>();
        private IEnumerable<EbxAssetEntry> _selectedAssets = Array.Empty<EbxAssetEntry>();

        private FrostyDataExplorer _selectedDataExplorer;
        private FrostyDataExplorer _allDataExplorer;
        private CheckBox _meshCheck;
        private CheckBox _textureCheck;
        private CheckBox _audioCheck;
        private CheckBox _skinnedMeshCheck;
        private Button _exportButton;
        private ILogger _logger;

        static BulkExporter()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(BulkExporter), new FrameworkPropertyMetadata(typeof(BulkExporter)));
        }

        public BulkExporter(ILogger logger = null)
        {
            this._logger = logger;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _selectedDataExplorer = GetTemplateChild(PART_SelectedDataExplorer) as FrostyDataExplorer;
            _allDataExplorer = GetTemplateChild(PART_DataExplorer) as FrostyDataExplorer;
            _meshCheck = GetTemplateChild(PART_Mesh) as CheckBox;
            _textureCheck = GetTemplateChild(PART_Texture) as CheckBox;
            _skinnedMeshCheck = GetTemplateChild(PART_SkinnedMesh) as CheckBox;
            _audioCheck = GetTemplateChild(PART_Audio) as CheckBox;
            _textureCheck = GetTemplateChild(PART_Texture) as CheckBox;
            _exportButton = GetTemplateChild(PART_ExportButton) as Button;

            _meshCheck.Click += filterChecks_Checked;
            _skinnedMeshCheck.Click += filterChecks_Checked;
            _textureCheck.Click += filterChecks_Checked;
            _audioCheck.Click += filterChecks_Checked;
            _exportButton.Click += ExportButton_Click;
            var loadTsv = (Button)GetTemplateChild(PART_LoadTsv);
            loadTsv.Click += LoadTsv_Click;

            _selectedDataExplorer.ExplorerContextMenu = new ContextMenu();
            _selectedDataExplorer.ExplorerContextMenu.Items.Add(new MenuItem
            {
                Icon = GetImage("ExcludeRecursive.png"),
                Header = "Exclude",
                Command = ExcludeClick
            });
            _selectedDataExplorer.AssetContextMenu = new ContextMenu();
            _selectedDataExplorer.AssetContextMenu.Items.Add(new MenuItem
            {
                Icon = GetImage("Exclude.png"),
                Header = "Exclude",
                Command = ExcludeAssetClick
            });

            _allDataExplorer.ExplorerContextMenu = new ContextMenu();
            _allDataExplorer.ExplorerContextMenu.Items.Add(new MenuItem
            {
                Icon = GetImage("IncludeRecursive.png"),
                Header = "Include",
                Command = IncludeClick
            });
            _allDataExplorer.AssetContextMenu = new ContextMenu();
            _allDataExplorer.AssetContextMenu.Items.Add(new MenuItem
            {
                Icon = GetImage("Include.png"),
                Header = "Include",
                Command = IncludeAssetClick
            });

            Loaded += BulkExporter_Loaded;
        }

        private void BulkExporter_Loaded(object sender, RoutedEventArgs e)
        {
            if (_allDataExplorer.ItemsSource != null)
                return;

            FilterUpdated();

            ReloadAllAssets();
            _selectedDataExplorer.ItemsSource = _selectedAssets;
        }

        private RelayCommand ExcludeClick => new RelayCommand((o) =>
        {
            var path = _selectedDataExplorer.SelectedPath;
            if (_manifestAssets != null)
            {
                _manifestAssets.RemoveWhere(asset => InFolder(asset, path));
                ReloadSelectedAssets();
                return;
            }

            _included_paths.RemoveAll(p => p.StartsWith(path, StringComparison.OrdinalIgnoreCase));
            if (!_excluded_paths.Contains(path))
                _excluded_paths.Add(path);

            ReloadSelectedAssets();
        });

        private RelayCommand ExcludeAssetClick => new RelayCommand((o) =>
        {
            var asset = _selectedDataExplorer.SelectedAsset as EbxAssetEntry;
            if (asset == null)
                return;
            if (_manifestAssets != null)
            {
                if (IsManifestType(asset))
                    _manifestAssets.Remove(asset);
                ReloadSelectedAssets();
                return;
            }
            string path = asset.Name;

            if (_excluded_paths.Contains(path))
                return;
            _included_paths.Remove(path);
            _excluded_paths.Add(path);

            ReloadSelectedAssets();
        });

        private RelayCommand IncludeClick => new RelayCommand((o) =>
        {
            var path = _allDataExplorer.SelectedPath;
            if (_manifestAssets != null)
            {
                _manifestAssets.UnionWith(_allAssets.Where(asset => InFolder(asset, path) && IsManifestType(asset)));
                ReloadSelectedAssets();
                return;
            }

            _excluded_paths.RemoveAll(p => p.StartsWith(path, StringComparison.OrdinalIgnoreCase));
            if (!_included_paths.Contains(path))
                _included_paths.Add(path);

            ReloadSelectedAssets();
        });

        private RelayCommand IncludeAssetClick => new RelayCommand((o) =>
        {
            var asset = _allDataExplorer.SelectedAsset as EbxAssetEntry;
            if (asset == null)
                return;
            if (_manifestAssets != null)
            {
                if (IsManifestType(asset))
                    _manifestAssets.Add(asset);
                ReloadSelectedAssets();
                return;
            }
            string path = asset.Name;

            if (_included_paths.Contains(path))
                return;
            _excluded_paths.Remove(path);
            _included_paths.Add(path);

            ReloadSelectedAssets();
        });

        private static bool InFolder(EbxAssetEntry asset, string path) =>
            path != null && (path.Trim('/').Length == 0 ||
                asset.Name.StartsWith(path.Trim('/') + "/", StringComparison.OrdinalIgnoreCase));

        private static bool IsManifestType(EbxAssetEntry asset) =>
            Exporter.MeshAssetTypes.Contains(asset.Type) || Exporter.SkinnedMeshAssetTypes.Contains(asset.Type) ||
            Exporter.TextureAssetTypes.Contains(asset.Type);

        private void LoadTsv_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Title = "Load TSV", Filter = "Tab-separated values (*.tsv)|*.tsv|All files (*.*)|*.*" };
            if (dialog.ShowDialog() != true)
                return;

            var errors = new List<string>();
            var resolved = new Dictionary<string, EbxAssetEntry>(StringComparer.OrdinalIgnoreCase);
            List<string> paths = null;
            try
            {
                paths = TsvManifest.Read(dialog.FileName, path =>
                {
                    var entry = App.AssetManager.GetEbxEntry(path);
                    if (entry != null)
                        resolved[path] = entry;
                    return entry?.Type;
                }, errors);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is InvalidDataException || ex is Microsoft.VisualBasic.FileIO.MalformedLineException ||
                ex is System.Text.DecoderFallbackException)
            {
                errors.Add(ex.Message);
            }
            if (errors.Count > 0)
            {
                foreach (string error in errors)
                    App.Logger.LogError("{0}", error);
                MessageBox.Show(string.Join(Environment.NewLine, errors.Take(6)) +
                    (errors.Count > 6 ? Environment.NewLine + "See the Frosty log for all errors." : ""),
                    "TSV could not be loaded");
                return;
            }

            _manifestAssets = new HashSet<EbxAssetEntry>(paths.Select(path => resolved[path]));
            _meshCheck.IsChecked = _manifestAssets.Any(a => Exporter.MeshAssetTypes.Contains(a.Type));
            _skinnedMeshCheck.IsChecked = _manifestAssets.Any(a => Exporter.SkinnedMeshAssetTypes.Contains(a.Type));
            _textureCheck.IsChecked = _manifestAssets.Any(a => Exporter.TextureAssetTypes.Contains(a.Type));
            _audioCheck.IsChecked = false;
            _audioCheck.IsEnabled = false;
            FilterUpdated();
            ReloadSelectedAssets();
            App.Logger.Log("Loaded {0} exact asset paths from TSV.", _manifestAssets.Count);
        }

        private void filterChecks_Checked(object sender, RoutedEventArgs e) => FilterUpdated();

        public void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            AssetCollection assets = _manifestAssets == null
                ? Exporter.EnumerateAllAssets(_included_paths.ToArray(), _excluded_paths.ToArray())
                : AssetCollection.FromEntries(_manifestAssets);
            var counts = assets.GetCounts();
            BulkExportSetting exportConfig;
            if (_manifestAssets != null)
            {
                exportConfig = new BulkExportSetting
                {
                    ExportMeshes = _meshCheck.IsChecked == true && counts.MeshCount > 0,
                    ExportSkinnedMeshes = _skinnedMeshCheck.IsChecked == true && counts.SkinnedMeshCount > 0,
                    ExportTextures = _textureCheck.IsChecked == true && counts.TextureCount > 0,
                    FlattenMesh = false
                };
                if (!exportConfig.ExportMeshes && !exportConfig.ExportSkinnedMeshes && !exportConfig.ExportTextures)
                {
                    MessageBox.Show("Select at least one mesh or texture to export.", "Bulk Export");
                    return;
                }
            }
            else
            {
                BulkExportWindow win = new BulkExportWindow(counts);
                win.ExportSetting.ExportMeshes = _meshCheck.IsChecked == true;
                win.ExportSetting.ExportSkinnedMeshes = _skinnedMeshCheck.IsChecked == true;
                win.ExportSetting.ExportTextures = _textureCheck.IsChecked == true;
                win.ExportSetting.ExportAudio = _audioCheck.IsChecked == true;
                if (win.ShowDialog() != true)
                    return;

                exportConfig = win.ExportSetting;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Select Export Directory",
                Filter = "Directory|*.this.directory",
                FileName = "select"
            };

            string exportPath = "";

            if (dialog.ShowDialog() == true)
            {
                exportPath = dialog.FileName;
                exportPath = exportPath.Replace("\\select.this.directory", "");
                exportPath = exportPath.Replace(".this.directory", "");
                if (!Directory.Exists(exportPath))
                    Directory.CreateDirectory(exportPath);
            }
            else
                return;

            if (_manifestAssets != null)
                Exporter.ExportManifest(assets, exportPath, exportConfig);
            else
                assets.ExportAssets(exportPath, exportConfig);

            App.EditorWindow.DataExplorer.RefreshAll();
        }

        private Image GetImage(string name) => new Image()
        {
            Source = new ImageSourceConverter().ConvertFromString($"pack://application:,,,/BulkExporterPlugin;component/Images/{name}") as ImageSource
        };

        private void ReloadAllAssets()
        {
            var collection = Exporter.EnumerateAllAssets("/");

            _allAssets = collection.Meshes
                .Concat(collection.SkinnedMeshes)
                .Concat(collection.Textures)
                .Concat(collection.Audios);

            _allDataExplorer.ItemsSource = FilterAssets(_allAssets, _assetTypefilter);
        }

        private void ReloadSelectedAssets()
        {
            if (_manifestAssets != null)
            {
                _selectedAssets = _manifestAssets.OrderBy(asset => asset.Name, StringComparer.OrdinalIgnoreCase).ToList();
                _selectedDataExplorer.ItemsSource = FilterAssets(_selectedAssets, _assetTypefilter);
                return;
            }
            var collection = Exporter.EnumerateAllAssets(_included_paths.ToArray(), _excluded_paths.ToArray());

            _selectedAssets = collection.Meshes
                .Concat(collection.SkinnedMeshes)
                .Concat(collection.Textures)
                .Concat(collection.Audios);

            _selectedDataExplorer.ItemsSource = FilterAssets(_selectedAssets, _assetTypefilter);
        }

        private void FilterUpdated()
        {
            IEnumerable<string> types = Array.Empty<string>();

            if (_meshCheck.IsChecked == true)
                types = types.Concat(Exporter.MeshAssetTypes);
            if (_skinnedMeshCheck.IsChecked == true)
                types = types.Concat(Exporter.SkinnedMeshAssetTypes);
            if (_textureCheck.IsChecked == true)
                types = types.Concat(Exporter.TextureAssetTypes);
            if (_audioCheck.IsChecked == true)
                types = types.Concat(Exporter.AudioAssetTypes);

            _assetTypefilter = types.ToArray();

            _allDataExplorer.ItemsSource = FilterAssets(_allAssets, _assetTypefilter);
            _selectedDataExplorer.ItemsSource = FilterAssets(_selectedAssets, _assetTypefilter);
        }

        private IEnumerable<EbxAssetEntry> FilterAssets(IEnumerable<EbxAssetEntry> assets, string[] assetTypes) =>
            assets.Where(asset => assetTypes.Contains(asset.Type));
    }
}
