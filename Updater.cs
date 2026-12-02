using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LivrePrintAgent;

public sealed record UpdateInfo(Version Version, string TagName, string Notes, string AssetName, string AssetUrl, long AssetSize);

/// <summary>Atualização do próprio agente a partir da última release do GitHub (o .exe anexado a ela).</summary>
public static class Updater
{
    private const long MinimumExeSize = 1_000_000;

    public static Version CurrentVersion { get; } = typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0);

    public static string CurrentVersionText => $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{Math.Max(CurrentVersion.Build, 0)}";

    private static HttpClient CreateClient(AgentConfig config)
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"LivrePrintAgent/{CurrentVersionText}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        if (!string.IsNullOrWhiteSpace(config.UpdateToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", config.UpdateToken.Trim());
        }

        return client;
    }

    /// <summary>Devolve a versão mais nova se ela for maior que a instalada; null se já estiver atualizado.</summary>
    public static async Task<UpdateInfo?> CheckAsync(AgentConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.UpdateRepository))
        {
            throw new InvalidOperationException("O repositório de atualização não está configurado (updateRepository em agent.config.json).");
        }

        using var client = CreateClient(config);
        using var response = await client.GetAsync($"https://api.github.com/repos/{config.UpdateRepository.Trim()}/releases/latest");

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException(
                "Nenhuma versão publicada foi encontrada. Se o repositório for privado, informe updateToken em agent.config.json.");
        }

        response.EnsureSuccessStatusCode();

        var release = await response.Content.ReadFromJsonAsync<GitHubRelease>()
            ?? throw new InvalidOperationException("Resposta inválida do GitHub.");

        var tag = release.TagName ?? string.Empty;
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest))
        {
            throw new InvalidOperationException($"A versão \"{tag}\" da release não é válida (use algo como v1.2.0).");
        }

        var asset = release.Assets?.FirstOrDefault(item => string.Equals(item.Name, "LivrePrintAgent.exe", StringComparison.OrdinalIgnoreCase))
            ?? release.Assets?.FirstOrDefault(item => item.Name?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true)
            ?? throw new InvalidOperationException($"A release {tag} não tem o arquivo LivrePrintAgent.exe anexado.");

        // Compara só major.minor.patch (o Version do assembly tem 4 partes).
        var installed = new Version(CurrentVersion.Major, CurrentVersion.Minor, Math.Max(CurrentVersion.Build, 0));
        var available = new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0));

        return available > installed
            ? new UpdateInfo(available, tag, release.Body ?? string.Empty, asset.Name!, asset.Url!, asset.Size)
            : null;
    }

    /// <summary>
    /// Baixa o novo executável e troca o atual por ele. O Windows deixa renomear um .exe em uso, então o antigo vira
    /// .old (apagado na próxima inicialização) e o novo toma o lugar. Depois reabre o agente.
    /// </summary>
    public static async Task DownloadAndInstallAsync(AgentConfig config, UpdateInfo update, Action shutdown)
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Não foi possível localizar o executável.");
        var downloaded = exe + ".new";
        var backup = exe + ".old";

        using (var client = CreateClient(config))
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, update.AssetUrl);
            request.Headers.Accept.Clear();
            request.Headers.Accept.ParseAdd("application/octet-stream");

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            await using var source = await response.Content.ReadAsStreamAsync();
            await using var target = File.Create(downloaded);
            await source.CopyToAsync(target);
        }

        try
        {
            var info = new FileInfo(downloaded);
            if (info.Length < MinimumExeSize || !IsExecutable(downloaded))
            {
                throw new InvalidOperationException("O arquivo baixado não é um executável válido.");
            }

            try { File.Delete(backup); } catch { /* o Move abaixo avisa se não der */ }

            File.Move(exe, backup);
            try
            {
                File.Move(downloaded, exe);
            }
            catch
            {
                File.Move(backup, exe); // desfaz: o agente atual continua funcionando
                throw;
            }
        }
        catch
        {
            try { File.Delete(downloaded); } catch { /* sem importância */ }
            throw;
        }

        Log.Info($"Atualizado de {CurrentVersionText} para {update.Version}. Reiniciando.");
        Process.Start(new ProcessStartInfo(exe, AgentArgs.Restart) { UseShellExecute = false });
        shutdown();
    }

    /// <summary>Apaga o executável antigo deixado por uma atualização anterior.</summary>
    public static void CleanupOldFiles()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe is null) return;

            File.Delete(exe + ".old");
            File.Delete(exe + ".new");
        }
        catch
        {
            // Tenta de novo na próxima inicialização.
        }
    }

    private static bool IsExecutable(string path)
    {
        using var stream = File.OpenRead(path);
        return stream.ReadByte() == 'M' && stream.ReadByte() == 'Z';
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        [JsonPropertyName("body")] public string? Body { get; set; }
        [JsonPropertyName("assets")] public List<GitHubAsset>? Assets { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("size")] public long Size { get; set; }
    }
}
