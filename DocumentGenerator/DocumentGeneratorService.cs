using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace WorkSphere.API.DocumentGenerator
{
    public interface IDocumentGeneratorService
    {
        Task<string> RenderHtmlPreviewAsync(string wsDocumentCode, Dictionary<string, object?> payload, CancellationToken ct = default);
        Task<(byte[] PdfBytes, string FilePath)> GeneratePdfAsync(string wsDocumentCode, string outputFileNameWithoutExt, Dictionary<string, object?> payload, CancellationToken ct = default);
        string GetStorageFilePath(string documentRecordCode);
    }

    /// <summary>
    /// Bridges the Work-Sphere .NET backend to the standalone root Document-generator (Node.js + EJS + Puppeteer)
    /// strictly enforcing Work-Sphere (WS-*) document codes.
    /// </summary>
    public class DocumentGeneratorService : IDocumentGeneratorService
    {
        private readonly string _generatorRootDir;
        private readonly string _bridgeScriptPath;
        private readonly string _storageDir;
        private readonly ILogger<DocumentGeneratorService> _logger;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public DocumentGeneratorService(IWebHostEnvironment env, ILogger<DocumentGeneratorService> logger)
        {
            _logger = logger;

            // Resolve the standalone Document-generator folder at workspace root (or via DOCUMENT_GENERATOR_PATH)
            var configured = Environment.GetEnvironmentVariable("DOCUMENT_GENERATOR_PATH");
            if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
            {
                _generatorRootDir = Path.GetFullPath(configured);
            }
            else
            {
                var candidate = Path.GetFullPath(Path.Combine(env.ContentRootPath, "..", "Document-generator"));
                _generatorRootDir = candidate;
            }

            _bridgeScriptPath = Path.Combine(_generatorRootDir, "src", "bridge.js");
            _storageDir = Path.Combine(env.ContentRootPath, "GeneratedDocuments");
            Directory.CreateDirectory(_storageDir);
        }

        public string GetStorageFilePath(string documentRecordCode)
        {
            var safeName = string.Concat(documentRecordCode.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
            return Path.Combine(_storageDir, $"{safeName}.pdf");
        }

        public async Task<string> RenderHtmlPreviewAsync(
            string wsDocumentCode,
            Dictionary<string, object?> payload,
            CancellationToken ct = default)
        {
            EnsureWorkSphereCode(wsDocumentCode);

            var bridgeInput = new
            {
                code = WorkSphereDocumentCodes.Normalize(wsDocumentCode),
                mode = "html",
                data = payload
            };

            var responseJson = await ExecuteNodeBridgeAsync(bridgeInput, ct);
            using var doc = JsonDocument.Parse(responseJson);
            if (!doc.RootElement.TryGetProperty("ok", out var okProp) || !okProp.GetBoolean())
            {
                throw new InvalidOperationException("Document generator returned an unsuccessful HTML preview response.");
            }

            return doc.RootElement.GetProperty("html").GetString() ?? string.Empty;
        }

        public async Task<(byte[] PdfBytes, string FilePath)> GeneratePdfAsync(
            string wsDocumentCode,
            string outputFileNameWithoutExt,
            Dictionary<string, object?> payload,
            CancellationToken ct = default)
        {
            EnsureWorkSphereCode(wsDocumentCode);
            Directory.CreateDirectory(_storageDir);

            var outputPath = GetStorageFilePath(outputFileNameWithoutExt);
            var bridgeInput = new
            {
                code = WorkSphereDocumentCodes.Normalize(wsDocumentCode),
                mode = "pdf",
                outputPath,
                data = payload
            };

            var responseJson = await ExecuteNodeBridgeAsync(bridgeInput, ct);
            using var doc = JsonDocument.Parse(responseJson);
            if (!doc.RootElement.TryGetProperty("ok", out var okProp) || !okProp.GetBoolean())
            {
                throw new InvalidOperationException("Document generator failed to render PDF.");
            }

            if (!File.Exists(outputPath))
            {
                throw new FileNotFoundException("Generated PDF file was not written by Document-generator.", outputPath);
            }

            var bytes = await File.ReadAllBytesAsync(outputPath, ct);
            return (bytes, outputPath);
        }

        private static void EnsureWorkSphereCode(string wsDocumentCode)
        {
            if (!WorkSphereDocumentCodes.IsValidWorkSphereCode(wsDocumentCode))
            {
                var validCodes = string.Join(", ", WorkSphereDocumentCodes.Catalog.Select(c => c.Code));
                throw new ArgumentException(
                    $"Invalid Work-Sphere document code '{wsDocumentCode}'. Only WS-* codes are permitted ({validCodes}).");
            }
        }

        private async Task<string> ExecuteNodeBridgeAsync(object bridgeInput, CancellationToken ct)
        {
            if (!File.Exists(_bridgeScriptPath))
            {
                throw new FileNotFoundException(
                    $"Standalone Document-generator bridge not found at '{_bridgeScriptPath}'. Ensure Document-generator exists at the workspace root.");
            }

            var psi = new ProcessStartInfo
            {
                FileName = "node",
                Arguments = $"\"{_bridgeScriptPath}\"",
                WorkingDirectory = _generatorRootDir,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardInputEncoding = Encoding.UTF8,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var process = new Process { StartInfo = psi };
            process.Start();

            var inputJson = JsonSerializer.Serialize(bridgeInput, JsonOptions);
            await process.StandardInput.WriteAsync(inputJson);
            process.StandardInput.Close();

            var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = process.StandardError.ReadToEndAsync(ct);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(45));

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("Document-generator timed out while rendering the document.");
            }

            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            if (process.ExitCode != 0)
            {
                _logger.LogError("Document-generator bridge failed (exit {ExitCode}): {StdErr}", process.ExitCode, stderr);
                throw new InvalidOperationException($"Document-generator error: {(string.IsNullOrWhiteSpace(stderr) ? stdout : stderr)}");
            }

            return stdout;
        }
    }
}
