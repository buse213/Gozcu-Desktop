using System.ComponentModel;
using System.Diagnostics;
using Gozcu.Scanner.Models;

namespace Gozcu.Scanner
{
    public class ProcessScanner
    {
        public Process[] GetRunningProcesses()
        {
            return Process.GetProcesses();
        }

        public Task<List<ProcessInfo>> GetProcessInfosAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() => GetProcessInfos(cancellationToken), cancellationToken);
        }

        public List<ProcessInfo> GetProcessInfos() => GetProcessInfos(CancellationToken.None);

        private List<ProcessInfo> GetProcessInfos(CancellationToken cancellationToken)
        {
            List<ProcessInfo> processes = new List<ProcessInfo>();

            cancellationToken.ThrowIfCancellationRequested();
            Process[] runningProcesses = GetRunningProcesses();

            try
            {
                foreach (Process process in runningProcesses)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    int pid = process.Id;
                    string name;

                    try
                    {
                        name = process.ProcessName;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                    {
                        // The process can exit before its name is read.
                        continue;
                    }

                    // Önce düşük yetkili yöntem, olmazsa MainModule
                    string? path = NativeProcess.TryGetPath(pid);
                    if (path is null)
                    {
                        try
                        {
                            path = process.MainModule?.FileName;
                        }
                        catch (Exception)
                        {
                            path = null;
                        }
                    }

                    processes.Add(new ProcessInfo(pid, name, path));
                }
            }
            finally
            {
                foreach (Process process in runningProcesses)
                    process.Dispose();
            }

            cancellationToken.ThrowIfCancellationRequested();
            return processes;
        }

        public Task<List<ProcessScanResult>> ScanAsync(CancellationToken cancellationToken = default)
            => ScanAsync(null, cancellationToken);

        public Task<List<ProcessScanResult>> ScanAsync(
            IProgress<ProcessScanResult>? progress, CancellationToken cancellationToken = default)
        {
            return Task.Run(() => Scan(progress, cancellationToken), cancellationToken);
        }

        public List<ProcessScanResult> Scan() => Scan(null, CancellationToken.None);

        private List<ProcessScanResult> Scan(
            IProgress<ProcessScanResult>? progress, CancellationToken cancellationToken)
        {
            var verifier = new AuthenticodeVerifier();
            var importReader = new ImportSignalReader();   // GOZ-29: aynı dosyayı bir kez okur (önbellekli)
            var signatures = new Dictionary<string, SignatureResult>(StringComparer.OrdinalIgnoreCase);
            var results = new List<ProcessScanResult>();

            foreach (ProcessInfo process in GetProcessInfos(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                SignatureResult signature;
                if (process.Path is not string path)
                {
                    signature = verifier.Verify(null);
                }
                else
                {
                    if (!signatures.TryGetValue(path, out SignatureResult? cached))
                    {
                        cached = verifier.Verify(path);
                        signatures.Add(path, cached);
                    }
                    signature = cached;
                }

                var result = new ProcessScanResult(process, signature, importReader.Read(process.Path));
                results.Add(result);
                progress?.Report(result);   // iptal edilse bile o ana kadarkiler çağırana ulaştı
            }

            cancellationToken.ThrowIfCancellationRequested();
            return results;
        }
    }
}