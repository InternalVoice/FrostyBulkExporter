using Microsoft.VisualBasic.FileIO;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BulkExporterPlugin.Models
{
    internal sealed class TsvManifest
    {
        internal static List<string> Read(string fileName, Func<string, string> getAssetType, List<string> errors)
        {
            var paths = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var reader = new TextFieldParser(fileName, new UTF8Encoding(false, true), true))
            {
                reader.SetDelimiters("\t");
                reader.HasFieldsEnclosedInQuotes = true;
                var header = reader.ReadFields() ?? Array.Empty<string>();
                int pathColumn = FindColumn(header, "Повний шлях у Frosty", "path");
                int formatColumn = FindColumn(header, "Формат експорту", "format");
                int typeColumn = FindColumn(header, "Тип ресурсу", "type");
                int lastColumn = Math.Max(pathColumn, Math.Max(formatColumn, typeColumn));

                while (!reader.EndOfData)
                {
                    long line = reader.LineNumber;
                    var fields = reader.ReadFields();
                    if (fields == null || fields.Length <= lastColumn)
                    {
                        errors.Add($"Line {line}: missing fields.");
                        continue;
                    }

                    string path = fields[pathColumn].Trim();
                    string expectedType = fields[typeColumn].Trim();
                    string format = fields[formatColumn].Trim();
                    string actualType = path.Length == 0 ? null : getAssetType(path);
                    string supportedFormat = null;
                    switch (actualType)
                    {
                        case "TextureAsset": supportedFormat = "PNG"; break;
                        case "RigidMeshAsset":
                        case "SkinnedMeshAsset":
                        case "CompositeMeshAsset": supportedFormat = "FBX"; break;
                    }

                    if (actualType == null)
                        errors.Add($"Line {line}: asset not found: {path}");
                    else if (!string.Equals(expectedType, actualType, StringComparison.OrdinalIgnoreCase))
                        errors.Add($"Line {line}: {path} is {actualType}, expected {expectedType}.");
                    else if (supportedFormat == null || !string.Equals(format, supportedFormat, StringComparison.OrdinalIgnoreCase))
                        errors.Add($"Line {line}: unsupported format {format} for {actualType}: {path}");
                    else if (seen.Add(path))
                        paths.Add(path);
                }
            }
            if (paths.Count == 0 && errors.Count == 0)
                errors.Add("The TSV contains no assets.");
            return paths;
        }

        private static int FindColumn(string[] header, string title, string alias)
        {
            int column = Array.FindIndex(header, field =>
                string.Equals(field.Trim(), title, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(field.Trim(), alias, StringComparison.OrdinalIgnoreCase));
            if (column < 0)
                throw new InvalidDataException($"Missing TSV column: {title} ({alias}).");
            return column;
        }
    }
}
