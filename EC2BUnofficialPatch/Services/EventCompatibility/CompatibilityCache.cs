using System;
using System.IO;

namespace EC2BUnofficialPatch.Services.EventCompatibility
{
    // Only GUID generations under the dedicated cache belong to us. Keep a lease
    // while the native loader can still be reading this generation.
    internal sealed class CompatibilityCache : IDisposable
    {
        readonly FileStream lease;
        internal readonly string DirectoryPath;

        internal CompatibilityCache(string root)
        {
            Directory.CreateDirectory(root);
            if (IsLink(root)) throw new IOException("事件兼容缓存目录是链接：" + root);
            foreach (string previous in Directory.GetDirectories(root))
                if (Guid.TryParseExact(Path.GetFileName(previous), "N", out _)) TryRetire(previous);

            DirectoryPath = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DirectoryPath);
            try { lease = OpenLease(DirectoryPath); }
            catch { TryRetire(DirectoryPath); throw; }
        }

        static FileStream OpenLease(string directory) =>
            new FileStream(Path.Combine(directory, ".active"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        static void TryRetire(string directory)
        {
            try
            {
                if (IsLink(directory)) return;
                using (OpenLease(directory)) { }
                Directory.Delete(directory, true);
            }
            catch (IOException) { /* in use or already retired; retry on next startup */ }
            catch (UnauthorizedAccessException) { /* leave inaccessible directories alone */ }
        }

        public void Dispose()
        {
            lease.Dispose();
            TryRetire(DirectoryPath);
        }
    }
}
