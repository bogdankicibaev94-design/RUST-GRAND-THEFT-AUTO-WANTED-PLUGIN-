using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Forms;

namespace BerriesStudio.Core;

public static class UpdateManager
{
    public const string CurrentVersion = "0.3.0";
    private const string ReleasesApi = "https://api.github.com/repos/bogdankicibaev94-design/RUST-GRAND-THEFT-AUTO-WANTED-PLUGIN-/releases/latest";

    public static async Task CheckAndOfferAsync(Form owner)
    {
        try
        {
            owner.Cursor = Cursors.WaitCursor;
            using var client = CreateClient();
            using var response = await client.GetAsync(ReleasesApi);
            response.EnsureSuccessStatusCode();
            await using var releaseStream = await response.Content.ReadAsStreamAsync();
            using JsonDocument releaseDoc = await JsonDocument.ParseAsync(releaseStream);
            JsonElement root = releaseDoc.RootElement;

            string tag = root.TryGetProperty("tag_name", out var tagValue) ? tagValue.GetString() ?? "" : "";
            string latestText = tag.StartsWith("xanima-v", StringComparison.OrdinalIgnoreCase)
                ? tag["xanima-v".Length..] : tag.TrimStart('v', 'V');
            if (!Version.TryParse(latestText, out Version? latest))
                throw new InvalidDataException("GitHub Release contains an invalid X Anima version.");
            if (!Version.TryParse(CurrentVersion, out Version? current))
                throw new InvalidOperationException("The installed application version is invalid.");

            if (latest <= current)
            {
                MessageBox.Show(owner, $"Установлена последняя версия X Anima {CurrentVersion}.",
                    "Обновления X Anima", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!root.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("GitHub Release does not contain update files.");

            var assetList = assets.EnumerateArray().Select(a => new
            {
                Name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                Url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : ""
            }).ToArray();

            string packageName = $"XAnima-Update-{latest}-win-x64.zip";
            string hashName = packageName + ".sha256";
            string packageUrl = assetList.FirstOrDefault(a => a.Name.Equals(packageName, StringComparison.OrdinalIgnoreCase))?.Url ?? "";
            string hashUrl = assetList.FirstOrDefault(a => a.Name.Equals(hashName, StringComparison.OrdinalIgnoreCase))?.Url ?? "";
            if (string.IsNullOrWhiteSpace(packageUrl) || string.IsNullOrWhiteSpace(hashUrl))
                throw new InvalidDataException("This release is missing the X Anima update package or SHA256 file.");

            var answer = MessageBox.Show(owner,
                $"Доступна X Anima {latest}. Сейчас установлена версия {CurrentVersion}.\r\n\r\nЗагрузить и установить обновление без повторного запуска установщика?",
                "Доступно обновление", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer != DialogResult.Yes) return;

            string updateRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XAnima", "Updates");
            Directory.CreateDirectory(updateRoot);
            string packagePath = Path.Combine(updateRoot, packageName);

            using var hashResponse = await client.GetAsync(hashUrl);
            hashResponse.EnsureSuccessStatusCode();
            string hashText = await hashResponse.Content.ReadAsStringAsync();
            string expectedHash = hashText.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            if (expectedHash.Length != 64 || !expectedHash.All(Uri.IsHexDigit))
                throw new InvalidDataException("The update SHA256 file is malformed.");

            using (var packageResponse = await client.GetAsync(packageUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                packageResponse.EnsureSuccessStatusCode();
                await using var input = await packageResponse.Content.ReadAsStreamAsync();
                await using var output = new FileStream(packagePath, FileMode.Create, FileAccess.Write, FileShare.None);
                await input.CopyToAsync(output);
            }

            await using (var file = File.OpenRead(packagePath))
            {
                byte[] actual = await SHA256.HashDataAsync(file);
                string actualHash = Convert.ToHexString(actual);
                if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Downloaded update failed SHA256 verification. The installation was not changed.");
            }

            string updaterSource = Path.Combine(AppContext.BaseDirectory, "Update-XAnima.ps1");
            if (!File.Exists(updaterSource))
                throw new FileNotFoundException("The update helper script is missing.", updaterSource);
            string updaterCopy = Path.Combine(updateRoot, "Update-XAnima.ps1");
            File.Copy(updaterSource, updaterCopy, true);

            string installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string arguments = "-NoProfile -ExecutionPolicy Bypass -File " + Quote(updaterCopy)
                + " -PackagePath " + Quote(packagePath)
                + " -InstallDir " + Quote(installDir)
                + " -ParentPid " + Environment.ProcessId
                + " -ExpectedSha256 " + Quote(expectedHash.ToUpperInvariant());

            var updateProcess = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell\\v1.0\\powershell.exe"),
                Arguments = arguments,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal,
                WorkingDirectory = updateRoot
            });
            if (updateProcess == null) throw new InvalidOperationException("Could not start the update helper.");

            MessageBox.Show(owner, "Пакет обновления скачан и проверен. X Anima закроется, обновится и запустится снова.",
                "Обновление X Anima", MessageBoxButtons.OK, MessageBoxIcon.Information);
            owner.BeginInvoke(new Action(Application.Exit));
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Не удалось проверить или установить обновление.\r\n\r\n" + ex.Message,
                "Обновление X Anima", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!owner.IsDisposed) owner.Cursor = Cursors.Default;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("XAnima-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
}
