using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Runix.Core.Models.Plugins;

namespace Runix.Infrastructure.Plugins;

public class PluginPackageEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public async Task<string> PackDirectoryAsync(string sourcePluginDirectory, string outputFilePath, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(sourcePluginDirectory))
        {
            throw new DirectoryNotFoundException($"Diretório de origem do plugin não encontrado: {sourcePluginDirectory}");
        }

        var manifestPath = Path.Combine(sourcePluginDirectory, "plugin.json");
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException($"Arquivo de manifesto 'plugin.json' obrigatório não encontrado no diretório: {sourcePluginDirectory}");
        }

        var manifestJson = await File.ReadAllTextAsync(manifestPath, Encoding.UTF8, cancellationToken);
        var manifest = JsonSerializer.Deserialize<PluginManifest>(manifestJson, JsonOptions);
        if (manifest == null)
        {
            throw new InvalidOperationException("Falha ao desserializar 'plugin.json'. O arquivo está malformado.");
        }

        var (isValid, error) = manifest.Validate();
        if (!isValid)
        {
            throw new InvalidOperationException($"Manifesto inválido: {error}");
        }

        var entryPointPath = Path.Combine(sourcePluginDirectory, manifest.EntryPoint);
        if (!File.Exists(entryPointPath))
        {
            throw new FileNotFoundException($"Script de entrada '{manifest.EntryPoint}' não encontrado no diretório do plugin.");
        }

        var destDir = Path.GetDirectoryName(outputFilePath);
        if (!string.IsNullOrWhiteSpace(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        if (File.Exists(outputFilePath))
        {
            File.Delete(outputFilePath);
        }

        ZipFile.CreateFromDirectory(sourcePluginDirectory, outputFilePath, CompressionLevel.Optimal, includeBaseDirectory: false);
        return outputFilePath;
    }

    public async Task<PluginManifest> ExtractPackageAsync(string packageFilePath, string targetDirectory, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(packageFilePath))
        {
            throw new FileNotFoundException($"Arquivo de pacote .rplugin não encontrado: {packageFilePath}");
        }

        Directory.CreateDirectory(targetDirectory);
        var fullTargetDirPath = Path.GetFullPath(targetDirectory);
        if (!fullTargetDirPath.EndsWith(Path.DirectorySeparatorChar))
        {
            fullTargetDirPath += Path.DirectorySeparatorChar;
        }

        using var archive = ZipFile.OpenRead(packageFilePath);

        // 1. Validar e ler plugin.json antes de extrair
        var manifestEntry = archive.GetEntry("plugin.json");
        if (manifestEntry == null)
        {
            throw new InvalidOperationException("O pacote .rplugin não contém o arquivo obrigatório 'plugin.json'.");
        }

        PluginManifest? manifest;
        using (var stream = manifestEntry.Open())
        using (var reader = new StreamReader(stream, Encoding.UTF8))
        {
            var json = await reader.ReadToEndAsync(cancellationToken);
            manifest = JsonSerializer.Deserialize<PluginManifest>(json, JsonOptions);
        }

        if (manifest == null)
        {
            throw new InvalidOperationException("O arquivo 'plugin.json' contido no pacote .rplugin está malformado.");
        }

        var (isValid, error) = manifest.Validate();
        if (!isValid)
        {
            throw new InvalidOperationException($"Manifesto do pacote inválido: {error}");
        }

        // 2. Extrair entradas com sanitização estrita de caminho (Anti-Zip Slip)
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name) && entry.FullName.EndsWith("/"))
            {
                // Diretório
                var dirPath = Path.GetFullPath(Path.Combine(fullTargetDirPath, entry.FullName));
                if (!dirPath.StartsWith(fullTargetDirPath, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Tentativa de extração maliciosa fora do diretório de destino: {entry.FullName}");
                }
                Directory.CreateDirectory(dirPath);
                continue;
            }

            var destPath = Path.GetFullPath(Path.Combine(fullTargetDirPath, entry.FullName));
            if (!destPath.StartsWith(fullTargetDirPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Tentativa de extração maliciosa fora do diretório de destino (Zip Slip): {entry.FullName}");
            }

            var parentDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            entry.ExtractToFile(destPath, overwrite);
        }

        return manifest;
    }
}
